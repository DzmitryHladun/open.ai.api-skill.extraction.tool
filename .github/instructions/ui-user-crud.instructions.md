# UI User CRUD Instructions

These steps define the UI flows to create, update, and delete a user in skill.extraction.tool.ui.

## Goals
- Provide "Create", "Update", and "Delete" actions on the main page next to Refresh.
- Reuse a single popup/modal for Create and Update.
- Use the existing API to create, update, and delete a user.
- Keep the UI minimal and consistent with the current styles.

## API Usage
- POST /users with payload: { email, firstName, lastName }.
- PUT /users/{id} with payload: { email, firstName, lastName }.
- DELETE /users/{id}.
- On success, refresh the users list.
- Show validation errors (400) inline in the popup.
- Show delete errors inline near the action area.

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.ui:
- src/views/HomeView.vue
- src/components/users/UserModal.vue
- src/composables/useUsers.ts

## Implementation Steps
1. Extend `useUsers`:
   - Add `createUser` method that calls POST `${VITE_API_BASE_URL}/users`.
   - Add `updateUser` method that calls PUT `${VITE_API_BASE_URL}/users/{id}`.
   - Add `deleteUser` method that calls DELETE `${VITE_API_BASE_URL}/users/{id}`.
   - Return created/updated user on success and refresh the list; return success boolean for delete.
2. Create or update `UserModal` component:
   - Props: `open` (boolean), `loading` (boolean), `error` (string | null), `mode` (create/update), `initialValue` (optional).
   - Emits: `close`, `created` (payload with email, firstName, lastName).
   - Include inputs for Email, First Name, Last Name.
   - Basic validation (required fields) before submit.
   - Display API error message in the modal.
3. Update `HomeView`:
   - Add "Create" button next to Refresh.
   - Add "Update" button next to Create; disable when no user is selected.
   - Add "Delete" button next to Update; disable when no user is selected or delete is loading.
   - Manage modal open/close state and mode.
   - Wire modal submit to `createUser` or `updateUser` depending on mode.
   - Prompt for confirmation before delete; on confirm, call `deleteUser` and refresh.
   - Clear selection after successful delete.

## UI Notes
- Follow the Vue 3 instructions from vuejs3.instructions.md.
- Use simple overlay and centered card for the modal.
- Keep buttons and inputs minimal.
- No external UI library unless necessary.
- Keep the update flow simple; selection can be via table row click.
- Keep confirmation simple; no extra modal required.

Ensure the project builds successfully after implementing the above steps.
