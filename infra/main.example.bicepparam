using 'main.bicep'

param namePrefix = 'tasklist'
param containerImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'
param enableHealthProbes = false

// Placeholder only. Real deploys pass SQL_ADMIN_PASSWORD from GitHub Actions.
// Do not commit a password you would actually use.
param sqlAdminPassword = 'replace-before-deploy'
