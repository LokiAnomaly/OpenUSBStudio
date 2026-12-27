# SPDX-License-Identifier: GPL-3.0-or-later
# Saves the newest USB storage events as XML, with identifying values removed. Reads only.
# Run in an elevated PowerShell:  .\tools\capture-fixtures.ps1
# Look through the output before sharing it.
param([string]$Out = "fixtures", [int]$Count = 10)

# Only these values are kept as they are. Everything else is replaced, so that nothing unexpected leaks.
$keep = 'Version', 'BusType', 'Capacity', 'Size', 'DiskNumber', 'FileSystem', 'PartitionStyle', 'VolumeCount',
        'ContainsRawVolumes', 'Manufacturer', 'Model', 'Revision', 'VendorId', 'ProductId', 'ProductRevision'

New-Item -ItemType Directory -Force $Out | Out-Null
$sources = @(
    @{ Channel = 'Microsoft-Windows-Partition/Diagnostic'; Id = 1001 },
    @{ Channel = 'Microsoft-Windows-Partition/Diagnostic'; Id = 1006 },
    @{ Channel = 'Microsoft-Windows-Storsvc/Diagnostic';   Id = 1001 })

foreach ($source in $sources) {
    $events = Get-WinEvent -FilterHashtable @{ LogName = $source.Channel; Id = $source.Id } `
        -MaxEvents $Count -ErrorAction SilentlyContinue
    $n = 0
    foreach ($event in $events) {
        [xml]$xml = $event.ToXml()
        $xml.Event.System.Computer = 'REDACTED'
        if ($xml.Event.System.Security) { $xml.Event.System.Security.RemoveAllAttributes() }
        foreach ($data in $xml.Event.EventData.Data) {
            if ($keep -contains $data.Name -or -not $data.InnerText) { continue }
            if ($data.Name -eq 'ParentId' -and $data.InnerText -match '^(USB\\VID_\w{4}&PID_\w{4})\\') {
                $data.InnerText = $Matches[1] + '\REDACTED'
            } else {
                $data.InnerText = 'REDACTED'
            }
        }
        $name = '{0}-{1}-{2}.xml' -f ($source.Channel.Split('-')[2].Split('/')[0]), $source.Id, $n++
        $xml.Save((Join-Path (Resolve-Path $Out) $name))
    }
    Write-Host "$($source.Channel) $($source.Id): $n saved"
}
