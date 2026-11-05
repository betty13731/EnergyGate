# Avalonia accessibility and validation

Use for accessible UI semantics, keyboard support, validation feedback, automation, and input errors.

- Ensure important operations can be reached and completed by keyboard, with visible focus and a logical tab order.
- Give controls meaningful labels/help text; do not communicate status through color alone.
- Keep validation errors associated with the relevant input and explain how to correct them. Preserve invalid state rather than silently coercing it.
- Use automation properties/peer behavior appropriate to the target control when custom visuals replace standard controls.
- Ensure transient UI such as popups, dialogs, and notifications has predictable focus, dismissal, and announcement behavior.
- Test at realistic font scaling/window sizes and avoid clipped critical information.
- Validate with keyboard-only interaction and available accessibility/automation tools in addition to visual inspection.
