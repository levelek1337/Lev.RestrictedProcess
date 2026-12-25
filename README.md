## Lev.RestrictedProcess

Windows library for running untrusted executables in a sandbox with CPU time, wall-clock, memory, I/O limits, and network isolation.

fork of https://github.com/NikolayIT/RestrictedProcess.NET in .NET 4.8 with small improvements and no bullshit.

## Requirements
- Windows 10 / 11
- .NET Framework 4.8
- compiles into just one .dll

## Usage

Check [Examples.cs](Examples.cs) .

## Network Isolation (`NetworkIsolationMode`)
- `None` (default) — no network isolation unless `BlockNetworkAccess = true`.
- `AppContainer` — runs the process in an AppContainer without network capabilities.
- `LowPrivilegeAppContainer` — blocks network + removes `ALL APPLICATION PACKAGES` access (no admin required, requires Windows Firewall service and `UseAlternateDesktop = false`).
- `Wfp` — kernel-level IPv4/IPv6 block via Windows Filtering Platform (requires admin, works with `UseAlternateDesktop = true`).
- `Strict` — `Wfp` + `LowPrivilegeAppContainer`.
- `EnforceProxyBlackhole = true` (default) — points `HTTP_PROXY`/`HTTPS_PROXY`/`ALL_PROXY`/`FTP_PROXY` to `http://127.0.0.1:1` when network isolation is enabled, even when Windows Firewall is off.

## License

Licensed under the [MIT License](LICENSE).
