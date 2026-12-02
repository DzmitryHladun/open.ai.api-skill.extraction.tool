# UI Users Table Instructions

These steps define the Users table UI for skill.extraction.tool.ui.

## Goals
- Display a list of users in a table on the main page.
- Columns: Email, First Name, Last Name, Created At.
- Support filtering, sorting, and pagination.
- Use existing API endpoints for data.
- Keep CSS minimal and simple.

## API Usage
- Use GET /users to retrieve the list.
- Assume the API base URL is configured via environment variable (ex: VITE_API_BASE_URL).
- Handle loading and error states.

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.ui:
- src/views/HomeView.vue (table placement)
- src/components/users/UsersTable.vue (table component)
- src/composables/useUsers.ts (data fetching and state)

## Implementation Steps
1. Create `useUsers` composable:
   - Fetch users from `${VITE_API_BASE_URL}/users`.
   - Expose reactive state: users, loading, error.
   - Provide a `refresh` method.
2. Create UsersTable component:
   - Accept users list as props.
   - Implement client-side filtering (text search across email/first/last).
   - Implement sorting by column (ascending/descending toggle).
   - Implement pagination (page size 10 by default).
3. Place UsersTable in HomeView:
   - Use `useUsers` to load data.
   - Show loading spinner on the center of the table.
   - Display toast notifications with the possibility to close them if loading or error occurs.
4. Keep CSS minimal:
   - Use basic table borders and spacing.
   - Avoid complex layouts and animations.

## Notes
- Follow the Vue 3 instructions from vuejs3.instructions.md.
- Use Composition API and TypeScript.
- Keep the UI lightweight; no heavy UI frameworks unless necessary.
- If a lightweight table helper is used, keep it minimal (ex: @tanstack/table-core).
- Ensure main page remains readable on mobile widths.

Ensure the project builds successfully after implementing the above steps.
