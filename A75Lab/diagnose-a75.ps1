# PnP metadata only. Does not open or send to a HID interface.
$ErrorActionPreference = 'Stop'
$rows = @(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match '(?i)VID_352D&PID_2383' } | ForEach-Object {
    $d = $_
    $ids = @((Get-PnpDeviceProperty -InstanceId $d.InstanceId -KeyName 'DEVPKEY_Device_HardwareIds' -ErrorAction SilentlyContinue).Data)
    [pscustomobject]@{ Name = $d.FriendlyName; Class = $d.Class; Status = $d.Status; HardwareIds = $ids }
})
$result = [pscustomobject]@{ Format = 'a75-pnp-metadata-v1'; Devices = $rows; Note = 'USB REV is not keyboard firmware. No HID reports sent.' }
$json = $result | ConvertTo-Json -Depth 6
$json
$json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'a75-pnp-metadata.json') -Encoding UTF8
