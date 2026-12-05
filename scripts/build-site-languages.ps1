<#
.SYNOPSIS
    Writes the landing page in every language that has a translation, and links the
    versions to each other.

.DESCRIPTION
    site/index.html is the English page and the only one edited by hand. Each element
    whose text is translated carries data-i18n="key", and an attribute that is translated
    is listed in data-i18n-attr="attribute:key". site/i18n/<language>.json holds the
    translations, each with the hash of the English it was made from.

    Build writes site/<folder>/index.html for every language file, fills the
    <!-- languages:... --> markers in all versions (the hreflang alternates, the footer
    switcher, the list the English page offers to visitors), and adds the language pages
    to sitemap.xml. It runs in publish-site.yml, like release-notes.ps1 -Mode Html, so the
    generated pages are never committed.

    A translation is used only while its hash matches the English it was made from, and
    only when its tags are the English tags in the same order. Otherwise that text shows in
    English, as the application shows an untranslated string, and the run reports it. The
    English page never waits for a translation.

    Extract prints the English texts with their hashes, which is what a translator starts
    from. Check reports what each language is missing, stale, or broken, and fails only on
    broken translations.

.PARAMETER Mode
    Build, Extract, or Check.

.PARAMETER Folder
    The site folder.

.PARAMETER BaseUrl
    The origin the pages are published at, for the absolute URLs search engines need.
#>
[CmdletBinding()]
param(
    [ValidateSet('Build', 'Extract', 'Check')]
    [string]$Mode = 'Build',
    [string]$Folder = 'site',
    [string]$BaseUrl = 'https://whiteboard.sqlbi.com'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$sourcePath = Join-Path $Folder 'index.html'
$source = [IO.File]::ReadAllText($sourcePath)

function Get-Normalized([string]$Text) {
    ($Text -replace '\s+', ' ').Trim()
}

function Get-SourceHash([string]$Text) {
    $bytes = [Text.Encoding]::UTF8.GetBytes((Get-Normalized $Text))
    $hash = [Security.Cryptography.SHA256]::HashData($bytes)
    ([Convert]::ToHexString($hash)).Substring(0, 12).ToLowerInvariant()
}

# The tags of a fragment, attributes included, in order. A translation has to keep them
# as they are: it rewords the text around them, but does not drop a link, change <code>
# into text, or touch an inline icon.
function Get-TagSequence([string]$Html) {
    ([regex]::Matches($Html, '<[^>]+>') | ForEach-Object { $_.Value }) -join "`n"
}

# Every translatable unit of the English page: the inner HTML of a data-i18n element, or
# the value of a data-i18n-attr attribute, with the place it occupies.
function Get-Units([string]$Html) {
    $units = [Collections.Generic.List[object]]::new()
    foreach ($open in [regex]::Matches($Html, '<([a-zA-Z][a-zA-Z0-9]*)\b[^>]*\sdata-i18n="([^"]+)"[^>]*>')) {
        $tag = $open.Groups[1].Value
        $start = $open.Index + $open.Length
        $depth = 1
        $scan = [regex]::new("<(/?)$tag\b[^>]*>", 'IgnoreCase')
        $position = $start
        $end = -1
        while ($depth -gt 0) {
            $next = $scan.Match($Html, $position)
            if (-not $next.Success) { throw "data-i18n=""$($open.Groups[2].Value)"": no closing </$tag>." }
            if ($next.Groups[1].Value -eq '/') { $depth-- } elseif (-not $next.Value.EndsWith('/>')) { $depth++ }
            $position = $next.Index + $next.Length
            if ($depth -eq 0) { $end = $next.Index }
        }
        $inner = $Html.Substring($start, $end - $start)
        $units.Add([pscustomobject]@{ Key = $open.Groups[2].Value; Start = $start; Length = $end - $start; Text = $inner; Kind = 'html' })
    }
    foreach ($tagMatch in [regex]::Matches($Html, '<[a-zA-Z][^>]*\sdata-i18n-attr="([^"]+)"[^>]*>')) {
        foreach ($pair in $tagMatch.Groups[1].Value -split ',') {
            $attribute, $key = $pair.Trim() -split ':', 2
            $valueMatch = [regex]::Match($tagMatch.Value, "\s$attribute=""([^""]*)""")
            if (-not $valueMatch.Success) { throw "data-i18n-attr names $attribute, which the tag does not have: $($tagMatch.Value)" }
            $group = $valueMatch.Groups[1]
            $units.Add([pscustomobject]@{ Key = $key; Start = $tagMatch.Index + $group.Index; Length = $group.Length; Text = $group.Value; Kind = 'attribute' })
        }
    }
    $duplicates = $units | Group-Object Key | Where-Object Count -gt 1
    if ($duplicates) { throw "Duplicate data-i18n keys: $(($duplicates.Name) -join ', ')" }
    $units
}

function Read-Languages {
    $files = Get-ChildItem (Join-Path $Folder 'i18n') -Filter '*.json' -ErrorAction SilentlyContinue | Sort-Object Name
    foreach ($file in $files) {
        $data = Get-Content $file.FullName -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
        foreach ($field in 'language', 'name', 'strings') {
            if (-not $data.ContainsKey($field)) { throw "$($file.Name) has no '$field'." }
        }
        [pscustomobject]@{
            Code    = $data.language
            Folder  = $data.language.ToLowerInvariant()
            Name    = $data.name
            Offer   = $data['offer']
            Strings = $data.strings
            File    = $file.Name
        }
    }
}

# The translation of one unit, or $null with the reason it cannot be used.
function Resolve-Unit($Unit, $Language) {
    if (-not $Language.Strings.ContainsKey($Unit.Key)) { return @{ Text = $null; Status = 'missing' } }
    $entry = $Language.Strings[$Unit.Key]
    if ($entry.source -ne (Get-SourceHash $Unit.Text)) { return @{ Text = $null; Status = 'stale' } }
    if ([string]::IsNullOrWhiteSpace($entry.text)) { return @{ Text = $null; Status = 'broken' } }
    if ($Unit.Kind -eq 'html' -and (Get-TagSequence $entry.text) -ne (Get-TagSequence $Unit.Text)) { return @{ Text = $null; Status = 'broken' } }
    if ($Unit.Kind -eq 'attribute' -and $entry.text.Contains('"')) { return @{ Text = $null; Status = 'broken' } }
    @{ Text = $entry.text; Status = 'ok' }
}

function Get-PageUrl($Language) {
    if ($null -eq $Language) { return "$BaseUrl/" }
    "$BaseUrl/$($Language.Folder)/"
}

function Get-Alternates($Languages) {
    $lines = @("<link rel=""alternate"" hreflang=""en"" href=""$BaseUrl/"">")
    $lines += $Languages | ForEach-Object { "<link rel=""alternate"" hreflang=""$($_.Code)"" href=""$(Get-PageUrl $_)"">" }
    $lines += "<link rel=""alternate"" hreflang=""x-default"" href=""$BaseUrl/"">"
    $lines -join "`n"
}

# The footer list of every version, each named in its own language. $Current is $null on
# the English page; links are relative so a local preview works too.
function Get-Switcher($Languages, $Current) {
    $prefix = if ($null -eq $Current) { '' } else { '../' }
    $items = @()
    $english = if ($null -eq $Current) { ' aria-current="page"' } else { '' }
    $englishHref = if ($null -eq $Current) { './' } else { '../' }
    $items += "<a href=""$englishHref"" hreflang=""en"" lang=""en"" data-site-language=""en""$english>English</a>"
    foreach ($language in $Languages) {
        $here = if ($null -ne $Current -and $language.Code -eq $Current.Code) { ' aria-current="page"' } else { '' }
        $items += "<a href=""$prefix$($language.Folder)/"" hreflang=""$($language.Code)"" lang=""$($language.Code)"" data-site-language=""$($language.Code)""$here>$($language.Name)</a>"
    }
    "<nav class=""languages"" aria-label=""Languages"">" + ($items -join '<span class="sep">&middot;</span>') + "</nav>"
}

function Get-Offers($Languages) {
    $offers = $Languages | Where-Object { $_.Offer } | ForEach-Object {
        [ordered]@{ code = $_.Code; url = "$($_.Folder)/"; text = $_.Offer }
    }
    '<script type="application/json" id="site-languages">' + (ConvertTo-Json @($offers) -Compress) + '</script>'
}

function Set-Marker([string]$Html, [string]$Name, [string]$Content) {
    $marker = "<!-- languages:$Name -->"
    if (-not $Html.Contains($marker)) { throw "site/index.html has no $marker." }
    $Html.Replace($marker, $Content)
}

# Links in a page one folder down: the English pages it links to are a level up, and the
# page itself stays where it is.
function Move-RelativeUrls([string]$Html) {
    [regex]::Replace($Html, '\s(href|src|poster)="([^"]*)"', {
        param($m)
        $value = $m.Groups[2].Value
        if ($value -match '^(https?:|mailto:|data:|#|/|\.\./)' -or $value -eq '' -or $value -like 'index.html*') { return $m.Value }
        " $($m.Groups[1].Value)=""../$value"""
    })
}

$units = Get-Units $source
$languages = @(Read-Languages)

if ($Mode -eq 'Extract') {
    $out = [ordered]@{}
    foreach ($unit in $units) { $out[$unit.Key] = [ordered]@{ source = (Get-SourceHash $unit.Text); text = (Get-Normalized $unit.Text) } }
    $out | ConvertTo-Json -Depth 3
    return
}

$broken = 0
$reports = @()
$pages = @{}
foreach ($language in $languages) {
    $html = $source
    $counts = @{ ok = 0; missing = 0; stale = 0; broken = 0 }
    $problems = @()
    foreach ($unit in ($units | Sort-Object Start -Descending)) {
        $resolved = Resolve-Unit $unit $language
        $counts[$resolved.Status]++
        if ($resolved.Status -in 'stale', 'broken') { $problems += "$($resolved.Status): $($unit.Key)" }
        if ($resolved.Text) { $html = $html.Remove($unit.Start, $unit.Length).Insert($unit.Start, $resolved.Text) }
    }
    $broken += $counts.broken
    $reports += "$($language.Code): $($counts.ok) of $($units.Count) translated, $($counts.missing) missing" +
        $(if ($problems) { "; " + ($problems -join ', ') } else { '' })

    $html = $html -replace '<html lang="en"', "<html lang=""$($language.Code)"" data-root=""../"""
    $html = $html.Replace('content="https://whiteboard.sqlbi.com/"', "content=""$(Get-PageUrl $language)""")
    $html = [regex]::Replace($html, '(<[^>]*\sdata-i18n-note\b[^>]*?)\shidden', '$1')
    $html = Move-RelativeUrls $html
    $html = Set-Marker $html 'alternates' ("<link rel=""canonical"" href=""$(Get-PageUrl $language)"">`n" + (Get-Alternates $languages))
    $html = Set-Marker $html 'switcher' (Get-Switcher $languages $language)
    $html = Set-Marker $html 'offers' ''
    $pages[$language.Folder] = $html
}

$reports | ForEach-Object { Write-Host $_ }

if ($Mode -eq 'Check') {
    if ($broken -gt 0) { throw "$broken translated text(s) are broken: their tags differ from the English, or they are empty." }
    return
}

foreach ($folderName in $pages.Keys) {
    $target = Join-Path $Folder $folderName
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $target 'index.html'), $pages[$folderName], [Text.UTF8Encoding]::new($false))
}

$english = Set-Marker $source 'alternates' ("<link rel=""canonical"" href=""$BaseUrl/"">`n" + (Get-Alternates $languages))
$english = Set-Marker $english 'switcher' (Get-Switcher $languages $null)
$english = Set-Marker $english 'offers' (Get-Offers $languages)
[IO.File]::WriteAllText($sourcePath, $english, [Text.UTF8Encoding]::new($false))

$sitemapPath = Join-Path $Folder 'sitemap.xml'
$sitemap = [IO.File]::ReadAllText($sitemapPath)
$entries = ($languages | ForEach-Object { "  <url><loc>$(Get-PageUrl $_)</loc></url>" }) -join "`n"
$sitemap = $sitemap.Replace("  <url><loc>$BaseUrl/</loc></url>", "  <url><loc>$BaseUrl/</loc></url>`n$entries")
[IO.File]::WriteAllText($sitemapPath, $sitemap, [Text.UTF8Encoding]::new($false))

Write-Host "Wrote $($pages.Count) language page(s)."
