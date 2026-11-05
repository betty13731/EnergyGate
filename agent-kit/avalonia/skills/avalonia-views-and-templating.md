# Avalonia views and templating

Use for view composition, `DataTemplate`, view locators, templated content, namescopes, and logical/visual tree issues.

- Prefer a simple typed `DataTemplate` for view-model-to-view composition before adding custom selectors or locator infrastructure.
- Keep reusable templates separate from shell-specific composition, and keep template selection deterministic.
- Treat each control/template as a data-context and namescope boundary. A control name in a nested template is not necessarily discoverable from its parent with `FindControl`.
- Use the logical tree for ownership/content relationships and the visual tree for rendered structure; choose deliberately and avoid repeated traversal in hot paths.
- Prefer direct references, commands, and bindings when ownership is already explicit; tree walking is not a substitute for clear composition.
- When content is missing, verify template selection, selected data type, resource scope, data context, and the final visual-tree bounds.
- Keep host-specific view locator behavior local to the application shell rather than embedding it in shared business models.
