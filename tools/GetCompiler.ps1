$ErrorActionPreference = 'Stop'
if ($env:ELVIN_RUNNER -ne 'github-hosted' -or !$env:RUNNER_TEMP) { throw 'Hosted runner required' }
$file = "$env:RUNNER_TEMP/inno.exe"
if ((Get-FileHash $file).Hash -ne 'A549929319F9120716677C685535CA4671E4B937B5FDC87E2585F32D8EB30E8C') { throw 'Unexpected compiler download' }
$signature = Get-AuthenticodeSignature $file
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Pyrsys B\.V\.') { throw 'Invalid compiler signature' }
$argsList = '/CURRENTUSER /PORTABLE=1 /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS /DIR="{0}\inno"' -f $env:RUNNER_TEMP
if ((Start-Process $file -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru).ExitCode) { throw 'Compiler extraction failed' }
