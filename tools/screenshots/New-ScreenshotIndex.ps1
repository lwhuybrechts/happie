<#
.SYNOPSIS
Writes a side-by-side index.html of screenshot sets, grouped by page.

.DESCRIPTION
The mode decides which states the index lists. The modes are read from Happie.E2ETests/Screenshots/ScreenshotModes.cs:
  FromManifest  lists the states of the manifest file of the mode (full, design).
  FromStateIds  lists the states whose id starts with one of the -StatePrefix values (focused), the same ids as HAPPIE_SCREENSHOT_STATES.

With two or more labels the script compares the first label (the baseline) with each later label while it generates the page,
unless -SkipDiff is set. A state counts as different when more than -ThresholdPercent percent of its pixels differ by more than
-Tolerance on a colour channel, in at least one viewport, or when its image exists in only one of the sets (marked new or removed).
The comparison runs in ScreenshotDiff.cs (System.Drawing with LockBits, compiled with Add-Type) and writes a diff image per
different state to {feature}-screenshots/diff/{baseline}-vs-{label}/.

A state with an open dialog has a sidecar {state-id}-{viewport}.json next to its PNG with the dialog box in device pixels. When a
full image differs, both sets have a sidecar and the boxes are equal, only that rectangle is compared. If no pixel inside it differs,
the status is background-only: treated as unchanged by the toggle, shown with a "background differs" label, counted separately.
Without sidecars (older sets) or with different boxes the full-image result stands.

The result is embedded in the page (data attributes per state). The page has two toggles that work with plain JavaScript, with no server:
  Only show changed states  on by default; hides identical and below-threshold states and shows how many are hidden.
  Show diff column          shows or hides the diff image next to each later set.
With -SkipDiff, or with one label, every state is listed and the changed-only toggle is disabled.

.EXAMPLE
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels before,light,dark
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels dark-round1,dark -OutputName index-round1.html
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels before,dark -Mode design -OutputName index-design.html
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels before,dark -SkipDiff
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature my-feature -Labels before,after -Mode focused -StatePrefix settings-modal-default,dish-stats-populated
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels before,light,dark -SkipFirst 60 -OutputName index-missing-states.html
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels before,dark -StatePrefix day-plan-,nudge-modal -OutputName index-day-plan.html
#>
param(
    [Parameter(Mandatory)][string]$Feature,
    [Parameter(Mandatory)][string[]]$Labels,
    [string]$OutputName = 'index.html',
    [string]$Mode = 'full',
    [string[]]$StatePrefix = @(),
    [int]$SkipFirst = 0,
    [double]$ThresholdPercent = 0.1,
    [int]$Tolerance = 8,
    [switch]$SkipDiff
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$screenshotsFolder = Join-Path $repositoryRoot 'Happie.E2ETests\Screenshots'

# Read the mode registry (one entry per line in ScreenshotModes.cs), so a new mode needs no change in this script.
$registrySource = Get-Content (Join-Path $screenshotsFolder 'ScreenshotModes.cs') -Raw
$modes = @([regex]::Matches($registrySource, 'new\("(?<name>[a-z]+)",\s*ScreenshotSelection\.(?<selection>\w+),\s*"(?<manifest>[^"]+)"') | ForEach-Object {
    [pscustomobject]@{ Name = $_.Groups['name'].Value; Selection = $_.Groups['selection'].Value; Manifest = $_.Groups['manifest'].Value }
})

$modeEntry = $modes | Where-Object { $_.Name -eq $Mode } | Select-Object -First 1
if (-not $modeEntry)
{
    throw "There is no mode '$Mode'. Available modes: $(($modes | ForEach-Object { $_.Name }) -join ', ')."
}

$manifestPath = Join-Path $screenshotsFolder $modeEntry.Manifest
$directory = Join-Path $repositoryRoot "artifacts\$Feature-screenshots"

if (-not (Test-Path $directory))
{
    throw "The folder $directory does not exist. Capture a set first."
}

# The extra ForEach-Object unrolls the array, because Windows PowerShell 5.1 returns the parsed JSON array as one object.
$entries = @(Get-Content $manifestPath -Raw | ConvertFrom-Json | ForEach-Object { $_ })

# Optional filters: skip the first entries of the manifest, and keep only ids that start with one of the prefixes.
if ($SkipFirst -gt 0)
{
    $entries = @($entries | Select-Object -Skip $SkipFirst)
}

$availableIds = ($entries | ForEach-Object { $_.id }) -join ', '

# The same selection as the capture (ScreenshotStateSelector): an id or an id prefix, ordinal comparison.
if ($modeEntry.Selection -eq 'FromStateIds' -and $StatePrefix.Count -eq 0)
{
    throw "Mode '$Mode' selects states by id. Pass -StatePrefix with one or more state ids or prefixes. Available ids: $availableIds"
}

if ($StatePrefix.Count -gt 0)
{
    $entries = @($entries | Where-Object { $id = $_.id; $StatePrefix | Where-Object { $id.StartsWith($_, [System.StringComparison]::Ordinal) } })

    if ($entries.Count -eq 0)
    {
        throw "No state id starts with any of: $($StatePrefix -join ', '). Available ids: $availableIds"
    }
}

$title = "$Feature screenshots: $($Labels -join ' / ')"
$devices = 'phone', 'desktop'
$compare = ($Labels.Count -ge 2) -and (-not $SkipDiff)

function Format-Html([string]$text) { [System.Net.WebUtility]::HtmlEncode($text) }

# Compares the first label with every later label for each entry. Returns one result per entry, with a status per label and device.
function Get-Comparisons($entries)
{
    if (-not ('ScreenshotDiff' -as [type]))
    {
        Add-Type -Path (Join-Path $PSScriptRoot 'ScreenshotDiff.cs') -ReferencedAssemblies 'System.Drawing'
    }

    $baseline = $Labels[0]
    foreach ($label in $Labels | Select-Object -Skip 1)
    {
        $diffFolder = Join-Path $directory "diff\$baseline-vs-$label"
        if (Test-Path $diffFolder) { Remove-Item $diffFolder -Recurse -Force }
    }

    # Reads the dialog box sidecar of a picture as 'x,y,width,height', or returns $null when there is no usable sidecar (older sets).
    function Read-DialogBox([string]$path)
    {
        if (-not (Test-Path $path)) { return $null }

        try { $box = Get-Content $path -Raw | ConvertFrom-Json } catch { return $null }
        if ($null -eq $box -or $null -eq $box.Width -or $null -eq $box.Height -or $box.Width -le 0 -or $box.Height -le 0) { return $null }

        return "$($box.X),$($box.Y),$($box.Width),$($box.Height)"
    }

    foreach ($entry in $entries)
    {
        $perLabel = @()

        foreach ($label in $Labels | Select-Object -Skip 1)
        {
            foreach ($device in $devices)
            {
                $file = "$($entry.id)-$device.png"
                $baselineFile = Join-Path $directory "$baseline\$file"
                $otherFile = Join-Path $directory "$label\$file"
                $hasBaseline = Test-Path $baselineFile
                $hasOther = Test-Path $otherFile
                $status = 'missing'
                $percent = 0.0
                $diffRelative = $null

                if ($hasBaseline -and -not $hasOther) { $status = 'removed' }
                elseif ($hasOther -and -not $hasBaseline) { $status = 'new' }
                elseif ($hasBaseline -and $hasOther)
                {
                    $diffFile = Join-Path $directory "diff\$baseline-vs-$label\$file"
                    $result = [ScreenshotDiff]::Compare($baselineFile, $otherFile, $Tolerance, $diffFile)
                    $percent = 100.0 * $result[0] / $result[1]

                    if ($percent -gt $ThresholdPercent)
                    {
                        $status = 'changed'
                        $diffRelative = "diff/$baseline-vs-$label/$file"

                        # Only the background differs when both sets have the same dialog box and no pixel inside it differs.
                        $baselineBox = Read-DialogBox ([System.IO.Path]::ChangeExtension($baselineFile, '.json'))
                        $otherBox = Read-DialogBox ([System.IO.Path]::ChangeExtension($otherFile, '.json'))
                        if ($baselineBox -and $otherBox -and $baselineBox -eq $otherBox)
                        {
                            $box = $baselineBox -split ','
                            $region = [ScreenshotDiff]::CompareRegion($baselineFile, $otherFile, $Tolerance, [int]$box[0], [int]$box[1], [int]$box[2], [int]$box[3])
                            if ($region[1] -gt 0 -and $region[0] -eq 0) { $status = 'background-only' }
                        }
                    }
                    elseif ($result[0] -eq 0) { $status = 'identical' }
                    else { $status = 'below'; Remove-Item $diffFile -ErrorAction SilentlyContinue }
                }

                $perLabel += [pscustomobject]@{ Label = $label; Device = $device; Status = $status; Percent = $percent; Diff = $diffRelative }
            }
        }

        # The state status: new or removed when it exists in only one set, changed when pixels differ, background-only when only the
        # area around an identical dialog differs, otherwise unchanged.
        $statuses = @($perLabel | ForEach-Object { $_.Status })
        $stateStatus = 'unchanged'
        if ($statuses -contains 'changed') { $stateStatus = 'changed' }
        elseif ($statuses -contains 'new') { $stateStatus = 'new' }
        elseif ($statuses -contains 'removed') { $stateStatus = 'removed' }
        elseif ($statuses -contains 'background-only') { $stateStatus = 'background-only' }

        [pscustomobject]@{ Entry = $entry; Results = $perLabel; Status = $stateStatus }
    }
}

$comparisons = @()
if ($compare)
{
    $comparisons = @(Get-Comparisons $entries)
}

$css = 'body{font-family:sans-serif;margin:16px;background:#fafafa}h2{margin-top:32px;border-bottom:2px solid #999}h3{margin:16px 0 4px}p{margin:0 0 6px;color:#555;font-size:13px}.row{display:flex;gap:8px;align-items:flex-start;margin-bottom:8px}.col{flex:1;min-width:0}.col b{display:block;font-size:12px}.col img{max-width:100%;border:1px solid #ccc;display:block}.phone{flex-wrap:wrap}.phone .col{flex:0 0 auto;max-width:32%}.ph{padding:30px;background:#eee;border:1px dashed #999;color:#777;font-size:13px}.tag{display:inline-block;padding:1px 6px;border-radius:3px;color:#fff;font-size:12px;margin-left:6px}.tag.new{background:#2e7d32}.tag.removed{background:#c62828}.tag.changed{background:#e65100}.tag.background-only{background:#757575;font-size:11px}nav a{margin-right:8px}.toolbar{position:sticky;top:0;background:#fff;border:1px solid #ccc;padding:8px 12px;margin:8px 0;display:flex;gap:24px;align-items:center;z-index:5}.toolbar label{font-size:14px}.toolbar label.off{color:#999}[hidden]{display:none!important}.hide-diff .diffcol{display:none}'

$script = @'
(function () {
    var onlyChanged = document.getElementById('only-changed');
    var showDiff = document.getElementById('show-diff');
    var hiddenCount = document.getElementById('hidden-count');

    function apply() {
        var hideUnchanged = onlyChanged.checked && !onlyChanged.disabled;
        var hidden = 0;

        Array.prototype.forEach.call(document.querySelectorAll('.state'), function (state) {
            var hide = hideUnchanged && ['unchanged', 'background-only'].indexOf(state.getAttribute('data-status')) >= 0;
            state.hidden = hide;
            if (hide) hidden++;
        });

        // A page group is hidden when all its states are hidden. The navigation link follows the group.
        Array.prototype.forEach.call(document.querySelectorAll('.group'), function (group) {
            var visible = group.querySelector('.state:not([hidden])') !== null;
            group.hidden = !visible;
            var link = document.querySelector('nav a[href="#' + group.id + '"]');
            if (link) link.hidden = !visible;
        });

        document.body.classList.toggle('hide-diff', !showDiff.checked);

        if (hiddenCount) {
            hiddenCount.textContent = onlyChanged.disabled ? '' : hidden + ' of ' + document.querySelectorAll('.state').length + ' states hidden';
        }
    }

    onlyChanged.addEventListener('change', apply);
    showDiff.addEventListener('change', apply);
    apply();
})();
'@

$onlyChangedAttributes = if ($compare) { 'checked' } else { 'disabled' }
$onlyChangedClass = if ($compare) { '' } else { ' class="off"' }
$diffAttributes = if ($compare) { 'checked' } else { 'disabled' }
$diffClass = if ($compare) { '' } else { ' class="off"' }

$html = [System.Text.StringBuilder]::new()
[void]$html.AppendLine("<!DOCTYPE html><html><head><meta charset=`"utf-8`"><title>$(Format-Html $title)</title><style>$css</style></head><body><h1>$(Format-Html $title)</h1>")

if ($compare)
{
    [void]$html.AppendLine("<p>Baseline: <b>$(Format-Html $Labels[0])</b>. A state differs when more than $ThresholdPercent percent of its pixels differ by more than $Tolerance on a colour channel, or when it exists in only one set.</p>")
}
elseif ($SkipDiff)
{
    [void]$html.AppendLine('<p>The pixel comparison was skipped (-SkipDiff), so every state is shown.</p>')
}

[void]$html.AppendLine("<div class=`"toolbar`"><label$onlyChangedClass><input type=`"checkbox`" id=`"only-changed`" $onlyChangedAttributes> Only show changed states</label><span id=`"hidden-count`"></span><label$diffClass><input type=`"checkbox`" id=`"show-diff`" $diffAttributes> Show diff column</label></div><nav>")

$pages = $entries | ForEach-Object { $_.page } | Select-Object -Unique
foreach ($page in $pages)
{
    [void]$html.Append("<a href=`"#$page`">$page</a>")
}
[void]$html.AppendLine('</nav>')

function Add-ImageColumn([string]$caption, [string]$relativePath, [string]$missingText, [string]$extraClass)
{
    [void]$html.Append("<div class=`"col$extraClass`"><b>$(Format-Html $caption)</b>")

    if ($relativePath -and (Test-Path (Join-Path $directory $relativePath)))
    {
        [void]$html.AppendLine("<img loading=`"lazy`" src=`"$relativePath`" alt=`"$(Format-Html $caption)`"></div>")
    }
    else
    {
        [void]$html.AppendLine("<div class=`"ph`">$(Format-Html $missingText)</div></div>")
    }
}

foreach ($page in $pages)
{
    [void]$html.AppendLine("<section class=`"group`" id=`"$page`"><h2>$page</h2>")

    foreach ($entry in ($entries | Where-Object { $_.page -eq $page }))
    {
        $results = @()
        $stateStatus = 'unchanged'
        if ($compare)
        {
            $comparison = $comparisons | Where-Object { $_.Entry.id -eq $entry.id } | Select-Object -First 1
            $results = @($comparison.Results)
            $stateStatus = $comparison.Status
        }

        # Per-state diff info for the page script and for reading: the status and the changed share per label and viewport.
        $info = ($results | ForEach-Object { "$($_.Label)/$($_.Device)=$($_.Status):$([math]::Round($_.Percent, 3))" }) -join ' '
        $statusAttribute = if ($compare) { $stateStatus } else { 'all' }
        $tag = if ($stateStatus -in 'changed', 'new', 'removed') { "<span class=`"tag $stateStatus`">$stateStatus</span>" }
               elseif ($stateStatus -eq 'background-only') { "<span class=`"tag background-only`">background differs</span>" }
               else { '' }

        [void]$html.AppendLine("<div class=`"state`" data-id=`"$($entry.id)`" data-status=`"$statusAttribute`" data-diff=`"$(Format-Html $info)`"><h3>$($entry.id)$tag</h3><p>$(Format-Html $entry.description)</p>")

        foreach ($device in $devices)
        {
            [void]$html.AppendLine("<div class=`"row $device`">")
            $file = "$($entry.id)-$device.png"

            foreach ($label in $Labels)
            {
                Add-ImageColumn "$label - $device" "$label/$file" 'no image' ''

                # Each later label is followed by its diff image.
                $result = $results | Where-Object { $_.Label -eq $label -and $_.Device -eq $device } | Select-Object -First 1
                if ($result)
                {
                    $missingText = switch ($result.Status) { 'new' { 'new state: not in the baseline' } 'removed' { 'removed state: not in this set' } default { 'no visible difference' } }
                    $caption = "diff $($Labels[0]) vs $label - $device ($($result.Status), $([math]::Round($result.Percent, 2)) percent)"
                    Add-ImageColumn $caption $result.Diff $missingText ' diffcol'
                }
            }

            [void]$html.AppendLine('</div>')
        }

        [void]$html.AppendLine('</div>')
    }

    [void]$html.AppendLine('</section>')
}

[void]$html.AppendLine("<script>$script</script></body></html>")

$outputPath = Join-Path $directory $OutputName
[System.IO.File]::WriteAllText($outputPath, $html.ToString(), [System.Text.UTF8Encoding]::new($false))

if ($compare)
{
    foreach ($item in $comparisons)
    {
        $line = ($item.Results | ForEach-Object { "$($_.Label)/$($_.Device)=$($_.Status) $([math]::Round($_.Percent, 2))%" }) -join ', '
        Write-Verbose "$($item.Entry.id): $($item.Status): $line"
    }

    $changedCount = @($comparisons | Where-Object { $_.Status -eq 'changed' }).Count
    $newCount = @($comparisons | Where-Object { $_.Status -eq 'new' }).Count
    $removedCount = @($comparisons | Where-Object { $_.Status -eq 'removed' }).Count
    $backgroundOnlyCount = @($comparisons | Where-Object { $_.Status -eq 'background-only' }).Count
    $unchangedCount = @($comparisons | Where-Object { $_.Status -eq 'unchanged' }).Count
    Write-Host "Of $($comparisons.Count) states: $changedCount changed, $newCount new, $removedCount removed, $backgroundOnlyCount background-only, $unchangedCount unchanged (unchanged and background-only are hidden by default)."
}

Write-Output $outputPath
