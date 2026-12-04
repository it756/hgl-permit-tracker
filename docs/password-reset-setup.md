# Password reset deployment setup

The API uses ASP.NET Core Data Protection tokens for password reset. Reset links expire after one hour, are sent only to approved accounts, and are single-use. The forgot-password endpoint always returns the same response whether or not an eligible account exists.

## Production key storage

Before deploying outside Development:

1. Mount a persistent Railway volume at `/data` (or another writable path).
2. Provide this environment variable to the API:
   - `DataProtection__KeyRingPath=/data/data-protection-keys`
3. Ensure the mounted volume is writable by the API process. The API fails to start outside Development if the key-ring path is not configured.
4. Restrict access to the volume and preserve backups. Data Protection keys in this setup are persisted but not encrypted at rest; losing the key ring invalidates outstanding reset tokens.

Use one API instance unless all instances share the same persistent key ring.

The configured `EmailSettings:WebsiteUrl` must point to the frontend. Reset links use the `#reset-password` route, so the token and email remain in the browser fragment rather than being sent in the initial page request.

## API requests

The `EmployeeVisaManagement.Api.http` file includes examples for `POST /api/v1/Auth/forgot-password` and `POST /api/v1/Auth/reset-password`. The latter requires the email and token from the reset email plus matching `newPassword` and `confirmPassword` values.
