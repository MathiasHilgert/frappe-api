# Tests

Runner, isolation, coverage, clock and waits are build or CI checks. Everything else in this area is checked by the build or a test; the failure
message names the rule id. To find where a rule is checked, search the repo for its id.

- TEST-05 · Every test marks Arrange, Act, Assert, with exactly one Act
- TEST-06 · One behavior per test; every observable effect inside `Assert.Multiple()`
- TEST-09 · Test data comes from intent-named factories with fixed values
- TEST-10 · Test through the public interface
- TEST-24 · Pick the test kind by what can break
- TEST-23 · Every rule a change introduces has its own test
- TEST-16 · Tests share no mutable state

## TEST-05 · Every test marks Arrange, Act, Assert, with exactly one Act

- **Rule:** `// Arrange`, `// Act`, `// Assert` mark the three parts; there is one Act.
- **Why:** a reader finds the behavior under test at a glance; two Acts are two tests.

## TEST-06 · One behavior per test; every observable effect inside `Assert.Multiple()`

- **Rule:** a test proves one rule and checks every observable effect of it (result, persisted data, published event) in one
  `using (Assert.Multiple())` block.
- **Why:** one failure reports every broken effect at once.
- **Bad:** asserting the result and forgetting the stored row.

## TEST-09 · Test data comes from intent-named factories with fixed values

- **Rule:** build data with factories named for intent, valid defaults, parameters only for what the test highlights. Values are fixed; random
  values only as isolation keys, never for data a test asserts on.
- **Good:** `Given.OpenTable(seats: 4)`.

## TEST-10 · Test through the public interface

- **Rule:** exercise the handler, endpoint, adapter or consumer a caller uses; never a private member or an internal step.
- **Why:** tests that reach inside break on refactors that keep behavior.

## TEST-23 · Every rule a change introduces has its own test

- **Rule:** each requirement has a test; each case the rule names has its case; changed shared code gets a test proving its previous behavior
  still holds.
- **Why:** an untested rule is a wish.

## TEST-16 · Tests share no mutable state

- **Rule:** each test creates the rows, ids and clock it asserts on; nothing a test writes is read by another test. Shared fixtures hold only
  what never changes (the container, the migrated template, immutable reference data).
- **Why:** tests run in parallel; shared state makes a failure depend on the order and turns green runs into luck.
- **Bad:** a static `Order` created once and closed by one test while another expects it open.

## TEST-24 · Pick the test kind by what can break

- **Rule:** a business rule is proven by a domain unit test (no database, no doubles). A handler's decisions (not found, rejected, which
  root it changes, what it saves) are proven by a handler unit test over the in-memory fakes. Everything the database does (mapping,
  constraints, concurrency, the query an `I<Area>Queries` method runs, the command budget) is proven by an integration test on Postgres. A mocking
  library is only for what a fake cannot express: a port that fails, or a call that must be verified.
- **Why:** a fake proves the handler, never the database; a test that asserts on a fake's query result proves the fake. The contract suite
  keeps each fake honest, so a fake changes only together with its contract tests.
- **Good:** unit test: closing an unknown order answers not-found. Integration test: two closes of one order, one conflict.
  **Bad:** a unit test asserting the order of `FakeOrderReads.ListAsync`.
