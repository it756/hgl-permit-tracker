---
name: vms-ui-design
description: Refine the Employee Visa Management React interface, shared styles, responsive layouts, accessibility, or interaction details while preserving VMS workflows and brand identity.
---

# VMS UI design

Use this skill for frontend design and implementation in this repository. The product is an internal HR tool for employee permits, expiry follow-up, sheet review, notifications, audit history, and user administration. Optimize for quick scanning, predictable controls, and trustworthy records.

## Project constraints

- React 19, TypeScript, Vite; the app is primarily in `frontend/src/App.tsx`, with global styles in `App.css` and `index.css`.
- Preserve the existing routes, API contracts, authentication, page behavior, and Harvest Group / Permit Tracker identity.
- Avoid new dependencies unless the user asks and there is a clear need. Prefer existing components and CSS variables.
- Read the relevant page and styles before editing. Make the smallest coherent set of changes and validate with `npm run build` from `frontend`.

## Visual language

- Keep the current restrained forest-teal, slate, and pale neutral palette. Use semantic green/amber/red only for status meaning; maintain readable contrast.
- Use a clear type hierarchy: page title, section title, body, metadata. Prefer sentence case and readable body sizes; avoid tiny all-caps labels as the default.
- Align controls and content to a consistent spacing rhythm. Use borders to define groups and shadows sparingly. Reserve stronger emphasis for the primary action or urgent status.
- Keep cards purposeful. Avoid adding decorative gradients, gratuitous icons, repeated rounded containers, or dashboard ornament.
- Preserve familiar navigation and page content. Improve hierarchy, spacing, and consistency rather than redesigning flows.

## Components and behavior

- Buttons need consistent sizing, clear labels, visible hover/focus/disabled states, and adequate touch targets.
- Forms need associated labels, useful errors, keyboard operation, and stable layout.
- Tables must keep headers aligned with values, expose actions clearly, and scroll horizontally on narrow screens rather than clipping data.
- Pagination must reflect the server result, disable boundary actions, remain usable on mobile, and reset or clamp after query changes. Handle empty results without invalid page state.
- Status pills and alerts use consistent semantic colors and text; never communicate status by color alone.
- Loading, empty, and error states explain what is happening and what a person can do next.
- Respect reduced-motion preferences and use native keyboard focus indicators.

## Review

Check affected pages at desktop and narrow widths where possible. Confirm focus visibility, disabled states, and long content behavior. Do not claim runtime behavior is verified when only the production build was run.
