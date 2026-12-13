# Adoption REST API

Run the application first. The local base URL is `http://localhost:5080`. MVC pages and API sessions share the ASP.NET Core Identity cookie. JSON uses camelCase property names and string enum values, such as `"Cat"`, `"HDB"` and `"Pending"`. Application timestamps are UTC.

| Method and path | Access | Result |
| --- | --- | --- |
| GET `/api/pets` | Public | Available pets. Combine `name`, `species=Cat\|Dog`, `hdb=true` and `status=Available\|OnHold\|Adopted\|All`. |
| GET `/api/pets/{id}` | Public | Pet profile including the partner and full description. |
| GET `/api/antiforgery` | Public | Returns a request token and establishes the corresponding cookie. |
| POST `/api/auth/register` | Public | Accepts fullName, email, password and confirmPassword. Creates an adopter and signs them in. |
| POST `/api/auth/login` | Public | Accepts email, password and optional rememberMe. Sets an Identity cookie. |
| POST `/api/auth/logout` | Signed in | Clears the sign-in session. |
| POST `/api/applications` | Signed in | Creates a pending application for the caller. Returns 201, the new ID, version and Location header. |
| GET `/api/applications/me` | Signed in | Lists the caller’s applications with their current statuses. |
| GET `/api/applications/{id}` | Owner or responsible team | Returns form details, current decision and version. |
| PUT `/api/applications/{id}` | Owner or responsible team | Replaces the editable form fields on a pending application. Include its current version. |
| POST `/api/applications/{id}/withdraw` | Owner | Withdraws a pending application. Body contains its current version. |
| PATCH `/api/applications/{id}/status` | Responsible staff or admin | Accepts decision (Approved or Declined) and version. A successful update returns 204. |
| DELETE `/api/applications/{id}?version={guid}` | Responsible staff or admin | Removes a non-approved application. An approved record returns 409. |

## Try a complete application in PowerShell

Run the application in one terminal. In a second PowerShell terminal, run the following commands. Enter the adopter demo password when prompted. Keep the same web session and request a new token after each sign-in or logout.

```powershell
$base = "http://localhost:5080"
$token = Invoke-RestMethod "$base/api/antiforgery" -SessionVariable session
$headers = @{ "X-CSRF-TOKEN" = $token.token }
$login = Get-Credential -UserName "adopter@adoption.test" -Message "Enter the local demo password"
$body = @{ email = $login.UserName; password = $login.GetNetworkCredential().Password } | ConvertTo-Json
Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType "application/json" -Body $body -Headers $headers -WebSession $session

$token = Invoke-RestMethod "$base/api/antiforgery" -WebSession $session
$headers = @{ "X-CSRF-TOKEN" = $token.token }
$pets = Invoke-RestMethod "$base/api/pets?species=Cat&status=Available" -WebSession $session
$pet = $pets | Select-Object -First 1
$application = @{
    petId = $pet.petId
    housingType = "HDB"
    contactPhone = "60001234"
    hasPetExperience = $true
    otherPetsAtHome = $false
    remarks = "We have a quiet home and a secure settling-in room."
    confirmed = $true
} | ConvertTo-Json
$created = Invoke-RestMethod "$base/api/applications" -Method Post -ContentType "application/json" -Body $application -Headers $headers -WebSession $session
Invoke-RestMethod "$base/api/applications/$($created.applicationId)" -WebSession $session
```

A fresh demo database includes three available cats. A second submission for the same pending pet returns 409. Use **My applications** to edit or withdraw it.

| Response | Meaning |
| --- | --- |
| 400 | Input failed validation or the request token was missing or invalid. |
| 401 | Sign in before using this endpoint. |
| 403 | The current role lacks access to the operation. |
| 404 | The record is missing or outside the caller’s permitted scope. |
| 409 | The change conflicts with current data, such as a duplicate, a closed listing or a stale version. |
