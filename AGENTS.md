# ELVIN engineering rules

- Keep execution offline, per-user and unprivileged. No telemetry, key capture, input injection, cursor replacement or global hooks.
- Keep motion and behavior deterministic in Core; isolate Win32 in Windows, drawing in Rendering and UI/lifetime in App.
- Preserve signed desktop pixel coordinates, per-monitor scaling, click-through and no activation. Avoid rendering unchanged frames.
- Use .NET 10 on Windows. Run `dotnet build Elvin.slnx -c Release -warnaserror` and `dotnet test Elvin.slnx -c Release --no-build` after changes. Exercise the README desktop checklist for overlay edits.
- Update docs and record trade-offs. Ask before installing system tools, changing OS security, adding paid dependencies or pushing.
