# Crea una migración nueva después de cambiar las clases de Data\.
# Uso (desde la carpeta del proyecto):  .\nueva-migracion.ps1 AgregarPuntaje
param(
    [Parameter(Mandatory = $true)]
    [string]$Nombre
)

dotnet build
if ($LASTEXITCODE -ne 0) {
    Write-Host "La compilación falló. No se creó la migración." -ForegroundColor Red
    exit 1
}

dotnet ef migrations add $Nombre
if ($LASTEXITCODE -ne 0) {
    Write-Host "No se pudo crear la migración." -ForegroundColor Red
    exit 1
}

Write-Host "Migración '$Nombre' creada. Revisa la carpeta Migrations y luego ejecuta la app para aplicarla." -ForegroundColor Green
