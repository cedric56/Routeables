# The scoped CSS check of check-packages.sh, for a Windows machine without bash and unzip:
#   pwsh .github/scripts/check-scoped-css.ps1 artifacts
# Every scope ("b-" and ten characters) of the style sheet of a package must be in one of its libraries. The rewritten style sheets
# in obj/ are not rebuilt when the assembly is renamed, so a package packed from such a folder has rules that no component matches.
param([string]$Directory = 'artifacts')

Add-Type -AssemblyName System.IO.Compression.FileSystem

# One byte per character, so that a library can be searched as text.
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
$failed = $false
$checked = 0

function Read-Entry($entry) {
    $stream = $entry.Open()
    try {
        $memory = New-Object System.IO.MemoryStream
        $stream.CopyTo($memory)
        return , $memory.ToArray()
    }
    finally {
        $stream.Dispose()
    }
}

foreach ($file in Get-ChildItem -Path $Directory -Filter *.nupkg) {
    $package = [System.IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $sheets = @($package.Entries | Where-Object { $_.FullName -like '*.bundle.scp.css' })
        if ($sheets.Count -eq 0) { continue }

        $checked++
        $libraries = ''
        foreach ($entry in $package.Entries | Where-Object { $_.FullName -like 'lib/*.dll' }) {
            $libraries += $latin1.GetString((Read-Entry $entry))
        }

        $missing = @()
        foreach ($sheet in $sheets) {
            $css = [System.Text.Encoding]::UTF8.GetString((Read-Entry $sheet))
            foreach ($scope in [regex]::Matches($css, '\[(b-[a-z0-9]{10})\]') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
                # A string of the assembly is in UTF-16.
                $needle = $latin1.GetString([System.Text.Encoding]::Unicode.GetBytes($scope))
                if ($libraries.IndexOf($needle, [System.StringComparison]::Ordinal) -lt 0) { $missing += $scope }
            }
        }

        if ($missing.Count -gt 0) {
            $failed = $true
            Write-Host "ERROR $($file.Name): the style sheet has scopes that no library of the package uses ($($missing -join ', ')). Delete the bin and obj folders of the project and pack again." -ForegroundColor Red
        }
        else {
            Write-Host "OK    $($file.Name)"
        }
    }
    finally {
        $package.Dispose()
    }
}

if ($checked -eq 0) { Write-Host "No package with scoped CSS in $Directory." -ForegroundColor Yellow; exit 1 }
if ($failed) { exit 1 }
