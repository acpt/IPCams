# IPCams
Simple IP Camera viewer

## Build (.NET 11)
- Requires the .NET 11 SDK (11.0.100+, Visual Studio 2026 18.12+ or `dotnet` CLI), Windows x64 with an x86-64-v2 CPU (SSE4.2/POPCNT).
- `dotnet build -c Release` -> output in `bin\Release\` (IPCams.cfg is read from the working folder).
- Self-contained publish: `dotnet publish -c Release --self-contained -o publish\net11`
