$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    xelatex -interaction=nonstopmode main.tex
    bibtex main
    xelatex -interaction=nonstopmode main.tex
    xelatex -interaction=nonstopmode main.tex
}
finally {
    $auxPatterns = @("*.aux", "*.bbl", "*.blg", "*.lof", "*.lot", "*.out", "*.toc", "*.log", "*.fls", "*.fdb_latexmk", "*.synctex.gz")
    foreach ($pattern in $auxPatterns) {
        Remove-Item -Path $pattern -Force -ErrorAction SilentlyContinue
    }
    Pop-Location
}
