#!/usr/bin/env bash
# Generates two modules with every kind of artifact into a scratch copy of the repository, builds it and runs their
# tests. It proves the generators against the platform as it is now; the repository itself is never touched.
#
# Usage: check-scaffold.sh [--keep]   (--keep leaves the copy behind and prints where it is)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
scratch="$(mktemp -d)"
if [[ "${1:-}" == "--keep" ]]; then
    echo "scratch copy: $scratch"
else
    trap 'rm -rf "$scratch"' EXIT
fi

# Secrets and build output stay where they are.
tar --create --file - --directory "$root" \
    --exclude='./.git' --exclude='./artifacts' --exclude='bin' --exclude='obj' --exclude='node_modules' \
    --exclude='./deploy/.env' --exclude='./deploy/local' . | tar --extract --file - --directory "$scratch"
cd "$scratch"

dotnet tool restore >/dev/null
dotnet build src/Tools/Frappe.Cli --verbosity quiet

# The CLI is built once and called as it was built: nothing it generates is part of it.
frappe() {
    echo "frappe $*"
    dotnet src/Tools/Frappe.Cli/bin/Debug/net11.0/frappe.dll "$@"
}

# A module with an aggregate and one artifact of every kind.
frappe new module Orders --owner @frappe/orders
frappe new command Orders PlaceOrder --aggregate Order
frappe new command Orders ServeOrder --aggregate Order --noun Service
frappe new command Orders CloseOrder --aggregate Order --system
frappe new query Orders GetOrder --aggregate Order
frappe new query Orders ListOrders --aggregate Order
frappe new event Orders OrderPlaced
frappe new event Orders OrderServed
frappe new subscriber Orders CloseOrder --on OrderServedV1
frappe new command Orders PayOrder --aggregate Order --noun Payment
frappe new event Orders OrderPaid
frappe new saga Orders AwaitPayment --on OrderPlaced --until OrderPaidV1
frappe new job Orders ExpireOrders --aggregate Order

# A use case that changed after its endpoint was generated, so it is generated again and now has a body.
sed -i 's/ServeOrder(OrderId OrderId)/ServeOrder(OrderId OrderId, bool IsTakeaway = false)/' \
    src/Modules/Orders/Frappe.Orders.Application/Orders/ServeOrder/ServeOrder.cs
rm src/Modules/Orders/Frappe.Orders.Presentation/Orders/ServeOrder/ServeOrderEndpoint.cs \
    tests/Modules/Orders/Frappe.Orders.IntegrationTests/Orders/ServeOrderEndpointTests.cs
frappe new endpoint Orders ServeOrder --noun Service
frappe migration add Orders Order

# A second module, with the irregular names, that reacts to the first one.
frappe new module Kitchen --owner @frappe/kitchen
frappe new command Kitchen TakeOrder --aggregate Order
frappe new command Kitchen PrepareOrder --aggregate Order --system
frappe new subscriber Kitchen PrepareOrder --on Orders.OrderPlacedV1
frappe new command Kitchen SubmitDish --aggregate Dish
frappe new command Kitchen SendDish --aggregate Dish --noun Dispatch
frappe new query Kitchen GetDishSummary --aggregate Dish
frappe new command Kitchen AddItem --aggregate Item
frappe new query Kitchen ListItems --aggregate Item --paging offset
frappe new command Kitchen AddCategory --aggregate Category
frappe new query Kitchen ListCategories --aggregate Category

# Both keep an Order, and /orders is of the first: no two modules answer for one name, so the second gives its own another.
sed -i 's#/orders#/kitchen-orders#; s#"orders"#"kitchen-orders"#' \
    src/Modules/Kitchen/Frappe.Kitchen.Presentation/Orders/TakeOrder/TakeOrderEndpoint.cs \
    tests/Modules/Kitchen/Frappe.Kitchen.IntegrationTests/Orders/TakeOrderEndpointTests.cs
frappe migration add Kitchen OrdersAndDishes

# Nobody can guess the Spanish of a name, so it is left marked, and the tests fail until a person writes it.
for texts in AuditTexts ErrorTexts; do
    if ! grep --quiet --recursive --fixed-strings '[es] ' src/Modules/Orders src/Modules/Kitchen --include="*$texts.es.resx"; then
        echo "the generators left no text of $texts to translate" >&2
        exit 1
    fi
    sed -i 's/\[es\] //' src/Modules/{Orders,Kitchen}/*/*"$texts".es.resx
done

dotnet csharpier check .
eng/scripts/check-root-allowlist.sh
eng/scripts/check-suppressions.sh
eng/scripts/check-codeowners.sh
CI=true dotnet restore Frappe.slnx --locked-mode --verbosity quiet
dotnet build Frappe.slnx --verbosity quiet
dotnet build src/Modules/Orders/Frappe.Orders.slnf --no-restore --verbosity quiet
run() {
    local tests="$1"
    shift
    echo "testing $tests"
    dotnet run --project "$tests" --no-build -- --progress off "$@"
}
for tests in tests/Modules/*/*; do
    run "$tests"
done

# What the modules put on the wire shows up for review, and is accepted once somebody has seen it.
contracts="$(dotnet src/Tools/Frappe.Cli/bin/Debug/net11.0/frappe.dll contracts export)"
for subject in frappe.orders.order.placed.v1 frappe.orders.order.served.v1 frappe.orders.order.paid.v1; do
    if [[ "$contracts" != *"\"$subject\""* ]]; then
        echo "$subject is missing from the exported contracts" >&2
        exit 1
    fi
done
api_contract() {
    run tests/Hosts/Frappe.Hosts.IntegrationTests --treenode-filter '/*/*/ApiContractTests/*'
}

# The two suites that hold the contracts share nothing, so they run side by side. Sets cli and api to their results. What
# it is given goes to the suite of the tool.
contract_tests() {
    local cli_log api_log cli_run api_run
    cli_log="$(mktemp)"
    api_log="$(mktemp)"
    run tests/Tools/Frappe.Cli.IntegrationTests "$@" > "$cli_log" 2>&1 &
    cli_run=$!
    api_contract > "$api_log" 2>&1 &
    api_run=$!
    cli=0
    api=0
    wait "$cli_run" || cli=$?
    wait "$api_run" || api=$?
    cat "$cli_log" "$api_log"
    rm -f "$cli_log" "$api_log"
}
# Only the snapshots have to change here. The whole suite, which takes minutes, runs once they are accepted.
contract_tests --treenode-filter '/*/*/*/*TheCommittedSnapshot*'
if [[ "$cli" -eq 0 || "$api" -eq 0 ]]; then
    echo "a new contract changed no snapshot" >&2
    exit 1
fi
eng/scripts/accept-snapshots.sh
contract_tests
if [[ "$cli" -ne 0 || "$api" -ne 0 ]]; then
    echo "the contract tests fail with their snapshots accepted" >&2
    exit 1
fi
run tests/Frappe.ArchitectureTests
echo "Scaffold check passed."
