# Sobe a API e o front juntos (PC): em Development a API sobe o Vite do clone futmoleque-web ao lado.
# Se um dos dois cair com erro, os dois param. O F5 no Visual Studio faz o mesmo.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\iniciar.ps1

dotnet run --project (Join-Path $PSScriptRoot '..\src\FutMoleque.Api')
exit $LASTEXITCODE
