$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    # Filter non-directory entries from PATH so MiKTeX does not fail when scanning PATH
    $env:PATH = ($env:PATH -split ';' | Where-Object { $_ -and (Test-Path $_ -PathType Container) }) -join ';'
    xelatex -interaction=nonstopmode main.tex
    xelatex -interaction=nonstopmode main.tex
}
finally {
    $auxPatterns = @("*.aux", "*.log", "*.nav", "*.out", "*.snm", "*.toc", "*.vrb", "*.fls", "*.fdb_latexmk", "*.synctex.gz")
    foreach ($pattern in $auxPatterns) {
        Remove-Item -Path $pattern -Force -ErrorAction SilentlyContinue
    }
    Pop-Location
}
