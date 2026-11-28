# Copyright (c) 2026 Ali Hamidi - MIT License. See LICENSE in the repo root.
<#
.SYNOPSIS
    Computes the next semantic version (Major.Minor.Patch) for a release.
.DESCRIPTION
    Resolves the base version from the latest reachable vX.Y.Z git tag and
    AliHaFFMPEG/AliHaFFMPEG.csproj <Version>, then inspects Conventional Commits
    (and docs/CHANGELOG.md additions when unprefixed) since that tag to choose
    Major, Minor, or Patch automatically, or applies an explicit -Bump.
    Usage: pwsh ./scripts/Get-NextVersion.ps1 [-Bump Auto|Major|Minor|Patch] [-AsJson]
#>
param(
    [ValidateSet("Auto", "Major", "Minor", "Patch")]
    [string]$Bump = "Auto",
    [string]$RepoRoot = "",
    [switch]$AsJson
)

$ErrorActionPreference = "Stop"

$root = if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    Split-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) -Parent
} else {
    $RepoRoot
}

$csproj = Join-Path $root "AliHaFFMPEG/AliHaFFMPEG.csproj"
if (-not (Test-Path $csproj)) {
    throw "Could not find $csproj"
}

$csprojText = Get-Content $csproj -Raw
if ($csprojText -notmatch '<Version>(\d+\.\d+\.\d+)</Version>') {
    throw "Could not find <Version>x.y.z</Version> in $csproj"
}
$csprojVersion = [version]$Matches[1]

# Sort numerically by [version] so v2.10.0 beats v2.2.0 even if string ordering differs.
$latestTag = ""
$latestTagVersion = $null
$rawTags = @(git -C $root tag --list 'v[0-9]*' --merged HEAD 2>$null)
foreach ($t in $rawTags) {
    $trimmed = "$t".Trim()
    if ($trimmed -match '^v(\d+\.\d+\.\d+)$') {
        $parsed = [version]$Matches[1]
        if ($null -eq $latestTagVersion -or $parsed -gt $latestTagVersion) {
            $latestTagVersion = $parsed
            $latestTag = $trimmed
        }
    }
}

$baseVersion = if ($null -ne $latestTagVersion -and $latestTagVersion -gt $csprojVersion) {
    $latestTagVersion
} else {
    $csprojVersion
}

$range = if ($latestTag -ne "") { "$latestTag..HEAD" } else { "HEAD" }

$rawLog = @(git -C $root log --no-merges --format="%h%x1f%s%x1f%b%x1e" $range -- 2>$null) -join "`n"
$commits = @()
foreach ($record in ($rawLog -split [char]0x1e)) {
    $trimmedRecord = $record.Trim()
    if ($trimmedRecord -eq "") { continue }
    $parts = $trimmedRecord -split [char]0x1f, 3
    if ($parts.Length -lt 2) { continue }
    $hash = $parts[0].Trim()
    $subject = $parts[1].Trim()
    $body = if ($parts.Length -ge 3) { $parts[2] } else { "" }

    if ($subject -match '^chore\(release\):\s*release v\d+\.\d+\.\d+$' -or
        $subject -match '^Release v\d+\.\d+\.\d+$') {
        continue
    }

    $commits += [pscustomobject]@{
        Hash    = $hash
        Subject = $subject
        Body    = $body
    }
}

$csprojAlreadyAhead = ($null -ne $latestTagVersion) -and ($csprojVersion -gt $latestTagVersion)

if ($Bump -eq "Auto" -and $csprojAlreadyAhead) {
    $result = [pscustomobject]@{
        baseVersion     = $latestTagVersion.ToString(3)
        latestTag       = $latestTag
        csprojVersion   = $csprojVersion.ToString(3)
        nextVersion     = $csprojVersion.ToString(3)
        level           = "PreBumped"
        reason          = "AliHaFFMPEG.csproj <Version> ($($csprojVersion.ToString(3))) is already ahead of $latestTag"
        commitCount     = $commits.Count
        matchedSignals  = @()
    }
    if ($AsJson) { $result | ConvertTo-Json -Depth 4 } else { $result.nextVersion }
    return
}

if ($latestTag -ne "" -and $commits.Count -eq 0) {
    throw "No new commits found since $latestTag. Pass -Version explicitly to re-release."
}

$level = $Bump
$signals = New-Object System.Collections.Generic.List[string]

if ($Bump -eq "Auto") {
    $rank = 0 # 1=Patch, 2=Minor, 3=Major
    foreach ($c in $commits) {
        $isBreakingBody = $c.Body -match '(?m)^BREAKING[ -]CHANGE:\s*'
        $isBreakingHeader = $c.Subject -match '^[a-z][a-z0-9-]*(?:\([^)]+\))?!:\s*'
        if ($isBreakingBody -or $isBreakingHeader) {
            if ($rank -lt 3) { $rank = 3 }
            $signals.Add("[MAJOR] $($c.Hash) $($c.Subject)")
            continue
        }

        if ($c.Subject -match '^feat(?:\([^)]+\))?:\s*') {
            if ($rank -lt 2) { $rank = 2 }
            $signals.Add("[MINOR] $($c.Hash) $($c.Subject)")
            continue
        }

        if ($c.Subject -match '^[a-z][a-z0-9-]*(?:\([^)]+\))?:\s*') {
            if ($rank -lt 1) { $rank = 1 }
            $signals.Add("[PATCH] $($c.Hash) $($c.Subject)")
        } else {
            if ($rank -lt 1) { $rank = 1 }
            $signals.Add("[LEGACY->PATCH] $($c.Hash) $($c.Subject)")
        }
    }

    # Check docs/CHANGELOG.md diff for Added/Deprecated bullets even inside existing sections.
    if ($rank -lt 2) {
        $changelogPath = Join-Path $root "docs/CHANGELOG.md"
        if (Test-Path $changelogPath) {
            $diffLines = @(git -C $root diff -U9999 $range -- docs/CHANGELOG.md 2>$null)
            $currentSubSection = ""
            foreach ($line in $diffLines) {
                if ($line -match '^[+ ]##\s+') {
                    $currentSubSection = ""
                    continue
                }
                if ($line -match '^[+ ]###\s+(Added|Deprecated|Changed|Fixed|Security|Removed)\b') {
                    $currentSubSection = $Matches[1]
                    continue
                }
                if ($line -match '^\+\s*-\s+\S' -and ($currentSubSection -eq "Added" -or $currentSubSection -eq "Deprecated")) {
                    $rank = 2
                    $signals.Add("[MINOR] docs/CHANGELOG.md ($currentSubSection): $($line.Substring(1).Trim())")
                    break
                }
            }
        }
    }

    $level = switch ($rank) {
        3 { "Major" }
        2 { "Minor" }
        default { "Patch" }
    }
} else {
    foreach ($c in $commits) {
        $signals.Add("[$($Bump.ToUpperInvariant())] $($c.Hash) $($c.Subject)")
    }
}

$nextVersion = switch ($level) {
    "Major" { "$($baseVersion.Major + 1).0.0" }
    "Minor" { "$($baseVersion.Major).$($baseVersion.Minor + 1).0" }
    default { "$($baseVersion.Major).$($baseVersion.Minor).$($baseVersion.Build + 1)" }
}

$reason = if ($Bump -eq "Auto") {
    "Auto-detected $level from $($commits.Count) commit(s) in $range"
} else {
    "Explicit -$Bump bump from $($baseVersion.ToString(3))"
}

$result = [pscustomobject]@{
    baseVersion    = $baseVersion.ToString(3)
    latestTag      = $latestTag
    csprojVersion  = $csprojVersion.ToString(3)
    nextVersion    = $nextVersion
    level          = $level
    reason         = $reason
    commitCount    = $commits.Count
    matchedSignals = @($signals)
}

if ($AsJson) { $result | ConvertTo-Json -Depth 4 } else { $result.nextVersion }
