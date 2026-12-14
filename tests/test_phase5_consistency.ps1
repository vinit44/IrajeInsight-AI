param([string]$BaseUrl = 'http://localhost:5080')
$ErrorActionPreference = 'Stop'
$cases = @(
    @{ Q='How many employees are there?'; Expected=1000 },
    @{ Q='What is the total employee headcount?'; Expected=1000 },
    @{ Q='How many active employees are there?'; Expected=970 },
    @{ Q='How many inactive employees are there?'; Expected=30 },
    @{ Q='How many employees logged in today?'; Expected=330 },
    @{ Q='How many successful logins occurred today?'; Expected=407 },
    @{ Q='Show the top employees'; Status='clarify' }
)
$results = foreach ($mode in @('auto','precision')) {
    foreach ($test in $cases) {
        try {
            $body = @{question=$test.Q;mode=$mode} | ConvertTo-Json -Compress
            $r = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/search" -ContentType 'application/json' -Body $body -TimeoutSec 100
            $actual = $r.status
            if ($test.ContainsKey('Expected')) {
                $expected = $test.Expected
                $ok = $false
                if ($r.status -eq 'success' -and $r.rowCount -eq 1 -and $r.columns.Count -eq 1) {
                    $actual = $r.rows[0][0]
                    $ok = $null -ne $actual -and [decimal]$actual -eq [decimal]$expected
                }
            } else {
                $expected = $test.Status
                $ok = $actual -eq $expected
            }
            [pscustomobject]@{Mode=$mode;Question=$test.Q;Expected=$expected;Actual=$actual;Passed=$ok;Provider=$r.ai.provider}
        } catch {
            [pscustomobject]@{Mode=$mode;Question=$test.Q;Expected=if($test.ContainsKey('Expected')){$test.Expected}else{$test.Status};Actual='Request failed';Passed=$false;Provider=''}
        }
        Start-Sleep -Milliseconds 900
    }
}
$results | Format-Table -AutoSize -Wrap
$passed = @($results | Where-Object Passed).Count
Write-Host "Passed $passed / $($results.Count) consistency checks."
$results | Export-Csv -NoTypeInformation -Encoding UTF8 -Path (Join-Path $PSScriptRoot 'phase5_consistency_results.csv')
