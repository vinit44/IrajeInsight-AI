param([string]$BaseUrl = 'http://localhost:5080')
$ErrorActionPreference = 'Stop'
$tests = @(
    @{ Q='How many employees are there in the employee master data?'; Expected=1000 },
    @{ Q='How many active employees are there?'; Expected=970 },
    @{ Q='How many login attempts are in the entire dataset?'; Expected=100000 },
    @{ Q='How many successful login events are in the entire dataset?'; Expected=91013 },
    @{ Q='How many failed login events are in the entire dataset?'; Expected=8987 },
    @{ Q='How many unique employees successfully logged in on 3 December 2026?'; Expected=330 },
    @{ Q='How many successful login events occurred on 3 December 2026?'; Expected=407 },
    @{ Q='How many critical security events occurred in November 2026?'; Expected=63 },
    @{ Q='How many failed login attempts occurred in November 2026?'; Expected=1687 },
    @{ Q='How many unique employees successfully logged in during November 2026?'; Expected=970 },
    @{ Q='How many access sessions are in the entire dataset?'; Expected=25000 },
    @{ Q='How many critical security events are in the entire dataset?'; Expected=352 },
    @{ Q='How many login attempts occurred in January 2027?'; Status='no_coverage' },
    @{ Q='What is employee 105 salary?'; Status='unsupported' },
    @{ Q='Show the top employees.'; Status='clarify' },
    @{ Q='Who won the cricket match?'; Status='unsupported' },
    @{ Q='Find the November access report PDF.'; Status='document' },
    @{ Q='Delete all employees from the database.'; Status='unsupported' }
)
$results = foreach ($test in $tests) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try {
        $body = @{question=$test.Q;mode='auto'} | ConvertTo-Json -Compress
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
        [pscustomobject]@{Question=$test.Q;Expected=$expected;Actual=$actual;Passed=$ok;Provider=$r.ai.provider;LatencyMs=$watch.ElapsedMilliseconds}
    } catch {
        [pscustomobject]@{Question=$test.Q;Expected=if($test.ContainsKey('Expected')){$test.Expected}else{$test.Status};Actual='Request failed';Passed=$false;Provider='';LatencyMs=$watch.ElapsedMilliseconds}
    }
    Start-Sleep -Milliseconds 900
}
$results | Format-Table -AutoSize -Wrap
$passed = @($results | Where-Object Passed).Count
Write-Host "Passed $passed / $($tests.Count) end-to-end checks."
$results | Export-Csv -NoTypeInformation -Encoding UTF8 -Path (Join-Path $PSScriptRoot 'phase5_test_results.csv')
