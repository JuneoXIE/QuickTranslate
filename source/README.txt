Build: powershell.exe -NoProfile -ExecutionPolicy Bypass -File build.ps1
Uses Windows .NET Framework4.8 and standard assemblies, no extra runtime packages.
Selection.cs now contains ClipboardText: read-only Unicode clipboard access on UI STA,
empty-text errors and bounded busy retries. No UI Automation, SendInput, clipboard writes.
Program.cs reads clipboard only on the configured hotkey; dropdown reruns cached input.
Core.cs, hotkey transactions, DPAPI, engine APIs, balance and icon are unchanged.
Clipboard interface dependencies UIAutomationClient/Types/WindowsBase were removed.
Default Ctrl+T is retained for existing compatibility; user-configured shortcuts are preserved.
Tests use synthetic text/responses; no customer credential is bundled or billed.
