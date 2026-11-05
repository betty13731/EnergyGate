# Avalonia platform services

Use for storage providers, clipboard, launcher, file pickers, screens, platform APIs, and cross-platform integration.

- Depend on Avalonia's platform service abstractions or an application-owned interface rather than calling platform-specific APIs from shared view models.
- Request platform services from the correct `TopLevel`/window and handle the possibility that a provider or operation is unavailable/cancelled.
- Keep file-picker results as streams/URLs according to the returned contract; do not assume a local filesystem path on every platform.
- Make permissions, user cancellation, unsupported features, and I/O errors explicit; never turn them into success-shaped defaults.
- Isolate native code behind a narrow adapter and register implementations per target platform.
- Verify target framework, package, manifest/permission, and deployment requirements before adding platform code.
- Test supported platforms separately where user-visible behavior or native dialogs differ.
