# UI User Skills Instructions

These steps define the UI flow to manage a user's skills in skill.extraction.tool.ui.

## Goals
- Display the user's skills as a list.
- Allow adding and removing skills from the list.
- Persist changes using the existing API.
- Keep the UI minimal and consistent with current styles.

## API Usage
- Skills are part of the user payloads.
- Use GET /users and GET /users/{id} to read skills.
- Use PUT /users/{id} with payload: { email, firstName, lastName, skills } to update skills.
- On success, refresh the users list.

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.ui:
- src/views/HomeView.vue
- src/components/users/UserModal.vue
- src/components/users/UsersTable.vue
- src/composables/useUsers.ts
- src/models/users.ts

## Implementation Steps
1. Extend user models:
   - Add `skills: string[]` to user DTOs and form values.
2. Update `useUsers`:
   - Map skills from API responses.
   - Ensure `createUser` and `updateUser` send skills in the payload.
3. Update UsersTable:
   - Optionally add a Skills column (comma-separated) or a badge list.
   - Keep the table readable on mobile widths.
4. Update UserModal:
   - Add a skills input area (ex: text input with Add button, or comma-separated input).
   - Validate required fields; skills can be empty.
   - Keep duplicate skills from being added (case-insensitive).
5. Update HomeView:
   - Ensure selected user includes skills when opening update mode.
   - When saving, pass updated skills to `createUser` or `updateUser`.

## UI Notes
- Follow the Vue 3 instructions from vuejs3.instructions.md.
- Use minimal styling; reuse existing form and button styles.
- Keep skills editing simple and fast (no extra modal).

Ensure the project builds successfully after implementing the above steps.
