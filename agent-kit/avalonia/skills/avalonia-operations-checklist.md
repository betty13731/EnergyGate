# Avalonia implementation and debugging checklist

Use as a compact checklist when a task crosses multiple Avalonia topics.

## Before editing

- [ ] Read repository rules and the target project file; note target framework, Avalonia package versions, and platform.
- [ ] Reproduce the issue or define a verifiable behavior change.
- [ ] Locate the view, owner/template, view model, service, resource, and relevant tests.
- [ ] Select the smallest matching skill from this kit and check current official APIs.

## For missing, blank, or incorrect UI

- [ ] Is the expected view/template actually selected and instantiated?
- [ ] Does each template have the expected data type and `DataContext`?
- [ ] Are bindings valid and notifications raised for changed properties?
- [ ] Are names, resources, and relative bindings resolved in the correct namescope?
- [ ] Did the lifecycle/attached behavior run, and is it subscribed exactly once?
- [ ] Did asset/PDF/data loading succeed, and are stream/bitmap/native lifetimes valid?
- [ ] Are controls visible, non-zero-sized, unclipped, and arranged under valid constraints?
- [ ] Are UI updates on the UI thread, and are runtime exceptions/logs captured?
- [ ] Does input hit the intended control and use the correct coordinate space?

## Before completion

- [ ] Build the smallest affected project and run focused tests.
- [ ] Exercise the changed UI path in the running app when possible; inspect diagnostics for runtime-only issues.
- [ ] Distinguish build verification from runtime/visual verification in the final report.
- [ ] Review the diff for unrelated edits, stale comments, resource leaks, and ignored/untracked required files.
