param([string]$Before = 'artifacts/before.csv', [string]$After = 'artifacts/after.csv')
$ErrorActionPreference = 'Stop'
$baseline = Import-Csv $Before -Encoding utf8
$candidate = Import-Csv $After -Encoding utf8
function Summary($rows, $metric) {
    $values = foreach ($row in $rows) {
        $value = [double]$row.$metric
        if ($metric -in 'Ticks','Updates','Reads','Tracks','Covers') { $value /= [double]$row.Seconds }
        $value
    }
    $values | Measure-Object -Average -Maximum -Sum
}
foreach ($group in ($baseline | Group-Object Scenario -NoElement)) {
    $first = @($baseline | Where-Object Scenario -eq $group.Name)
    $second = @($candidate | Where-Object Scenario -eq $group.Name)
    if ($first.Count -ne $second.Count) { throw "Unmatched samples: $($group.Name)" }
    "### $($group.Name)"
    ''
    '| Metric | 6A mean / peak | 6B mean / peak | Δ mean | Δ % |'
    '|---|---:|---:|---:|---:|'
    foreach ($metric in $baseline[0].PSObject.Properties.Name | Select-Object -Skip 1) {
        $old = Summary $first $metric
        $new = Summary $second $metric
        $delta = $new.Average - $old.Average
        $percent = if ($old.Average -eq 0 -or $metric -in 'Uptime','Seconds') { '—' } else { '{0:+0.0;-0.0;0}%' -f (100*$delta/$old.Average) }
        '| {0} | {1:0.###} / {2:0.###} | {3:0.###} / {4:0.###} | {5:+0.###;-0.###;0} | {6} |' -f $metric,$old.Average,$old.Maximum,$new.Average,$new.Maximum,$delta,$percent
    }
    ''
}
