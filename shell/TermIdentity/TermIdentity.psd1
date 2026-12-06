@{
    RootModule        = 'TermIdentity.psm1'
    ModuleVersion     = '0.1.0'
    GUID              = '7b0f6a2e-3f7c-4b9a-9f0d-1d2c3e4f5a6b'
    Author            = 'TermIdentity'
    Description       = 'Give each terminal an icon, a sticker and a tab tag.'
    PowerShellVersion = '5.1'
    FunctionsToExport = @('Set-Identity', 'Clear-Identity', 'Get-Identity', 'Save-IdentityPreset', 'Get-IdentityPreset',
                          'Get-IdentityAsset', 'Import-IdentityAsset', 'Start-TermIdentity', 'Show-TermIdentity', 'Stop-TermIdentity')
    AliasesToExport   = @('sid')
}
