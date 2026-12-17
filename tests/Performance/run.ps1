param([ValidateSet(3,30,100)][int]$Lots=3)
$ErrorActionPreference='Stop'

$db='SmartParking_Test_P23_'+[guid]::NewGuid().ToString('N').Substring(0,8).ToUpper()
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:ConnectionStrings__DefaultConnection="Server=.\SQLEXPRESS;Database=$db;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
$env:SMARTPARKING_SEED_ADMIN=[guid]::NewGuid().ToString('N')+'Ab!'
$env:SP_TEST_PASSWORD=$env:SMARTPARKING_SEED_ADMIN
$env:SP_TEST_DB=$db
$env:SP_TEST_URL='http://localhost:5177'
$env:Security__GateApiKey=[guid]::NewGuid().ToString('N')
$env:Logging__LogLevel__Default='Error'
$exe=Join-Path (Get-Location) 'bin\Release\net10.0\SmartParking.exe'
if([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 5177){throw 'Port busy'}
sqlcmd -S .\SQLEXPRESS -E -C -b -d master -Q "CREATE DATABASE [$db]"
if($LASTEXITCODE){throw 'create'}
$p=$null
try {
 dotnet ef database update --no-build --configuration Release --connection $env:ConnectionStrings__DefaultConnection | Select-Object -Last 1
 if($LASTEXITCODE){throw 'setup'}
 & $exe --seed-demo --balanced
 if($LASTEXITCODE){throw 'seed'}
 $p=Start-Process -FilePath $exe -ArgumentList '--urls','http://localhost:5177' -PassThru -WindowStyle Hidden -WorkingDirectory (Get-Location).Path
 for($i=0;$i -lt 20;$i++){
  if($p.HasExited){throw 'server exited'}
  try{$r=Invoke-WebRequest -Uri 'http://localhost:5177/' -UseBasicParsing -TimeoutSec 8; if($r.StatusCode -eq 200){break}}catch{Start-Sleep -Milliseconds 500}
 }
 if($i -eq 20){throw 'start'}
 if(!(Test-Path -LiteralPath (Join-Path $env:TEMP "$db.jsonl"))){throw 'Build with -p:MeasureParking=true'}
 node tests/Performance/measure.cjs $Lots
 if($LASTEXITCODE){throw 'measure'}
}finally{
 if($p -and !$p.HasExited){$p.Kill();$p.WaitForExit()}
 $metrics=Join-Path $env:TEMP "$db.jsonl"
 if(Test-Path -LiteralPath $metrics){Remove-Item -LiteralPath $metrics}
 if($db -match '^SmartParking_Test_P23_[A-F0-9]{8}$'){
 sqlcmd -S .\SQLEXPRESS -E -C -b -d master -Q "ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$db]; SELECT COUNT(*) AS RemainingTestDatabase FROM sys.databases WHERE name='$db';"
 }
}
