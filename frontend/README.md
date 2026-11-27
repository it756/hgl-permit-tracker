# Employee Visa Management frontend

React and TypeScript client for the Employee Visa Management API.

## Run locally

1. Copy `.env.example` to `.env.local` and set the API URL if it differs from `http://localhost:5170/api/v1`.
2. Start the API using its HTTP development profile.
3. Run `npm install` once, then `npm run dev`.
4. Open the Vite URL shown in the terminal (normally `http://localhost:5173`).

The API allows the Vite development origin through its Development CORS policy. For a deployed frontend, configure the API's `Cors:AllowedOrigins` setting with the exact frontend origin.

## Included screens

- Sign in and HR registration
- Employee overview, search, create, update, and Excel export
- Google Sheets initial import preview and apply
- Sheet change checks, unmatched employee resolution, and Admin HR proposal review
- Notifications and read state
- Admin HR user listing and role promotion/demotion

Access tokens stay in memory. Refresh uses the API's HTTP-only cookie.
