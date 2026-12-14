param([string]$BaseUrl = 'http://localhost:5080')
$ErrorActionPreference = 'Stop'
# Expected answers apply only to the original synthetic snapshot; the API computes them from SQL.
$cases = @(
    @{ Question = 'How many employees are there?'; Expected = 1000 },
    @{ Question = 'What is the total employee headcount?'; Expected = 1000 },
    @{ Question = 'How many staff members do we have?'; Expected = 1000 },
    @{ Question = 'How many active employees are there?'; Expected = 970 },
    @{ Question = 'How many employees are currently inactive?'; Expected = 30 }
)
$results = foreach ($mode in @('auto','precision')) {
    foreach ($test in $cases) {
        try {
            $body = @{question=$test.Question;mode=$mode} | ConvertTo-Json -Compress
            $r = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/search" -ContentType 'application/json' -Body $body -TimeoutSec 30
            $actual = if ($r.status -eq 'success' -and $r.rowCount -eq 1 -and $r.columns.Count -eq 1) {$r.rows[0][0]} else {$r.status}
            $ok = $r.status -eq 'success' -and $null -ne $actual -and [string]$actual -eq [string]$test.Expected -and $r.planningMethod -eq 'business_rule' -and $null -eq $r.ai
            [pscustomobject]@{Mode=$mode;Question=$test.Question;Expected=$test.Expected;Actual=$actual;Planning=$r.planningMethod;Passed=$ok}
        } catch {
            [pscustomobject]@{Mode=$mode;Question=$test.Question;Expected=$test.Expected;Actual='Request failed';Planning='';Passed=$false}
        }
    }
}
$results | Format-Table -AutoSize -Wrap
$passed = @($results | Where-Object Passed).Count
Write-Host "Passed $passed / $($results.Count) deterministic headcount checks."
$results | Export-Csv -NoTypeInformation -Encoding UTF8 -Path (Join-Path $PSScriptRoot 'headcount_rule_results.csv')
if ($passed -ne $results.Count) { exit 1 }
