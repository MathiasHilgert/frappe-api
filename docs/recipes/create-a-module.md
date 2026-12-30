# Create a module

```sh
just new module Orders --owner @team
```

That creates the five projects, the two test projects and the first migration, and adds the module to the solution, the
hosts, CODEOWNERS, the labels and the commit scopes. It builds and its tests pass. The texts of its audit and
[the titles of its errors](write-a-text.md#the-title-of-an-error) have their files, still empty.

## Then

1. Create the first aggregate with [its first command](create-a-command.md).
2. Open only this module in the IDE: `src/Modules/Orders/Frappe.Orders.slnf`.
3. Run `just check`.

## Decide first

| Question | Rule |
| --- | --- |
| Is it a module at all? | It owns data and rules nobody else owns. Otherwise it is an aggregate of an existing module. |
| What is it called? | A plural noun of the business, in PascalCase. Its lower case is the schema and the first word of every contract, so it is permanent. |
| How does it talk to the others? | Only through Contracts. See [Layers](../guides/layers.md). |
