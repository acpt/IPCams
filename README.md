# IPCams
Simple IP Camera viewer

## Build (.NET 10)
- Requires the .NET 10 SDK (Visual Studio 2026 or `dotnet` CLI), Windows x64.
- `dotnet build -c Release` -> output in `bin\Release\` (IPCams.cfg is read from the working folder).
- Self-contained publish: `dotnet publish -c Release --self-contained -o publish\net10`
