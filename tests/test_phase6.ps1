param([string]$BaseUrl='http://localhost:5080')
$ErrorActionPreference='Stop'
$inventory=Invoke-RestMethod "$BaseUrl/api/documents"
if($inventory.count -ne 23){throw "Expected 23 documents, got $($inventory.count)"}
Write-Host 'PASS: 23 catalog entries'
foreach($mode in @('auto','precision')){
 foreach($i in 1..3){
  $body=@{question='How many failed login attempts occurred in November 2026?';mode=$mode}|ConvertTo-Json
  $r=Invoke-RestMethod "$BaseUrl/api/search" -Method Post -ContentType 'application/json' -Body $body -TimeoutSec 100
  if($r.status -ne 'success' -or $r.rows[0][0] -ne 1687 -or $r.planningMethod -ne 'business_rule'){throw "Monthly failed login test failed ($mode, $i)"}
  Write-Host "PASS: $mode monthly failed login $i"
 }
}
foreach($mode in @('auto','documents')){
 $body=@{question='Find the November access report PDF';mode=$mode}|ConvertTo-Json
 $r=Invoke-RestMethod "$BaseUrl/api/search" -Method Post -ContentType 'application/json' -Body $body -TimeoutSec 100
 $doc=@($r.documents|Where-Object {$_.period -eq '2026-11' -and $_.kind -eq 'pdf' -and $_.title -like '*Login and Access*'})
 if($r.status -ne 'document' -or $doc.Count -lt 1){throw "Report test failed ($mode)"}
 $file=Join-Path $env:TEMP ('iraje-test-'+[guid]::NewGuid()+'.pdf')
 try{Invoke-WebRequest -UseBasicParsing ($BaseUrl+$doc[0].downloadUrl) -OutFile $file; if((Get-Item $file).Length -lt 100){throw 'Invalid download'} }finally{Remove-Item $file -ErrorAction SilentlyContinue}
 Write-Host "PASS: $mode November report retrieval and download ($($r.engine))"
}
$body=@{question='Find the January 2027 access report PDF';mode='documents'}|ConvertTo-Json
$r=Invoke-RestMethod "$BaseUrl/api/search" -Method Post -ContentType 'application/json' -Body $body
if(@($r.documents).Count -ne 0){throw 'Out-of-coverage document matched'}
Write-Host 'PASS: unavailable period'
Write-Host 'Phase 6 smoke checks passed. Manually evaluate policy excerpt relevance and rerun with Elasticsearch stopped to test fallback.'
