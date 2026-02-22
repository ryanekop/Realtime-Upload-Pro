$url = "https://script.google.com/macros/s/AKfycbxZQBmLQj8jJruiN0r3q1Y2ZUorDbd0rRXEQWBkZArTksJcVd70LJO5OU5uPm8vGT8/exec"
$key = "98765432-10ABCDEF"

# Compute SHA256 hash
$sha256 = [System.Security.Cryptography.SHA256]::Create()
$bytes = [System.Text.Encoding]::UTF8.GetBytes($key)
$hash = [System.BitConverter]::ToString($sha256.ComputeHash($bytes)).Replace("-", "").ToLower()

$body = @{
    action = "activate"
    hash = $hash
    deviceId = "TEST-DEVICE-ID"
    deviceType = "Windows"
}

$json = $body | ConvertTo-Json

Write-Host "Sending request to: $url"
Write-Host "Key: $key"
Write-Host "Hash: $hash"
Write-Host "Body: $json"

try {
    $response = Invoke-RestMethod -Uri $url -Method Post -Body $json -ContentType "application/json"
    Write-Host "Response:"
    $response | Format-List
} catch {
    Write-Host "Error:"
    $_.Exception.Message
}
