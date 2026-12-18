# Sobe a API e o front juntos (PC). Precisa do clone futmoleque-web ao lado deste.
# Quem orquestra é o "npm run dev" do web: se um dos dois cair com erro, os dois param.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\iniciar.ps1

$web = Join-Path $PSScriptRoot '..\..\futmoleque-web'
if (-not (Test-Path (Join-Path $web 'package.json'))) {
    Write-Error "Clone o futmoleque-web ao lado do futmoleque-api ($web)."
    exit 1
}
if (-not (Test-Path (Join-Path $web 'node_modules'))) { npm install --prefix $web }
npm run dev --prefix $web
exit $LASTEXITCODE
