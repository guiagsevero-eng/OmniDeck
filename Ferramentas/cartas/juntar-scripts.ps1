# Poe os scripts de uma pasta dentro de um script.zip, trocando os que ja existem.
param([string]$zip,[string]$pasta); $ErrorActionPreference='Stop'; Add-Type -A System.IO.Compression,System.IO.Compression.FileSystem
$z=[IO.Compression.ZipFile]::Open((Resolve-Path $zip),'Update')
try { foreach($f in Get-ChildItem $pasta -Filter *.lua){ $e=$z.GetEntry("script/$($f.Name)"); if($e){$e.Delete()}; [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$f.FullName,"script/$($f.Name)") }; "entradas $($z.Entries.Count)" } finally { $z.Dispose() }
