$url = "https://script.google.com/macros/s/AKfycbxZQBmLQj8jJruiN0r3q1Y2ZUorDbd0rRXEQWBkZArTksJcVd70LJO5OU5uPm8vGT8/exec"
$key = "98765432-10ABCDEF"

# Simulating the exact request body from C#
$body = @{
    action = "activate"
    hash = $key # sending raw key because GetLicenseHash currently just Trims
    deviceId = "TEST-DEVICE-ID"
    deviceType = "Windows"
}

$json = $body | ConvertTo-Json

Write-Host "Sending request to: $url"
Write-Host "Body: $json"

try {
    $response = Invoke-RestMethod -Uri $url -Method Post -Body $json -ContentType "application/json"
    Write-Host "Response:"
    $response | Format-List
} catch {
    Write-Host "Error:"
    $_.Exception.Message
    if ($_.Exception.Response) {
        $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
        $reader.ReadToEnd()
    }
}
