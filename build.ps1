$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $speech = Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Recurse -Filter System.Speech.dll | Select-Object -First 1
    if (!$speech) { throw "System.Speech is required." }
    $options = @(
        "/nologo", "/codepage:65001", "/target:winexe", "/r:$($speech.FullName)",
        "/resource:Dictionaries\cet.tsv,cet", "/resource:Dictionaries\deck0.tsv,cet4",
        "/resource:Dictionaries\deck1.tsv,graduate", "/resource:Dictionaries\deck2.tsv,ielts",
        "/resource:Dictionaries\LICENSE,license", "/win32manifest:src\app.manifest",
        "/out:dist\WordFloat.exe", "src\WordFloat.cs"
    )
    & $compiler @options
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }
    Copy-Item Dictionaries\LICENSE dist\DICTIONARY-LICENSE.txt
} finally {
    Pop-Location
}
