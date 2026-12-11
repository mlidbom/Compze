function Import-LabGuestCredential {
    <#
    .SYNOPSIS
    The credential of the lab machine's guest account, which PowerShell Direct reaches the guest with

    .DESCRIPTION
    Reads it from the lab's folder on this machine (Get-LabMachine), where C-VM-CreateLabMachine copied it from the
    machine it cloned: Deskmancer's D-VM-SaveGuestCredential saves that one, as JSON whose password is encrypted with
    this machine's DPAPI key, so it decrypts on this machine only.

    The machine's key, not a user's, as Export-Clixml would use: the C-VM-* commands run over WinRM on the Hyper-V host
    the lab's folder names (Get-ConfiguredHyperVHost, Invoke-LabCommandOnHyperVHost), and a WinRM session there can't
    use a user's DPAPI key until that user has signed in at the host. Until 2026-12-11 every C-VM-* command failed after each restart of threadripper, such as Windows
    Update's, until Magnus signed in there. The cost: any program on this machine can read the guest's password. The
    guest is a throwaway test machine, with a local account.
    #>
    $credentialPath = (Get-LabMachine).GuestCredentialPath
    if (-not (Test-Path -LiteralPath $credentialPath)) {
        throw "The lab guest's credential is not at $credentialPath. C-VM-CreateLabMachine copies it there from Deskmancer's C:\DeskmancerVMLab\guest-credential.json, which Deskmancer's D-VM-SaveGuestCredential saves; copy that file there."
    }
    $saved = Get-Content -Raw -LiteralPath $credentialPath | ConvertFrom-Json
    $passwordBytes = [Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($saved.PasswordEncryptedForThisMachine), $null, [Security.Cryptography.DataProtectionScope]::LocalMachine)
    [pscredential]::new($saved.UserName, (ConvertTo-SecureString ([Text.Encoding]::UTF8.GetString($passwordBytes)) -AsPlainText -Force))
}
