# Privacy and local data

ELVIN runs without an account, network service, analytics or update checks. While active it samples cursor position and queries Windows for monitor layout, visible window geometry, state and coverage to position or hide the companion. It does not record keys, capture screen contents, collect document titles or store a timeline of cursor positions or windows.

`%LOCALAPPDATA%\ELVIN` contains preferences (`settings.json`, including a remembered placement when enabled) and local diagnostic messages (`elvin.log`). Errors can include timestamps and local paths. Review and redact logs before sharing. Diagnostics stays local. About displays a copyable project address; visiting GitHub is optional.

Optional sign-in startup records the executable path in the current user's Windows Run key. Disable startup before moving the program. Uninstall retains preferences and logs. To remove them, exit ELVIN and delete only those ELVIN data files after backing up anything needed. Build tools and GitHub CI access external package services; they are not runtime features.
