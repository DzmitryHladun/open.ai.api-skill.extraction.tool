# UI User CV Uploading Instructions

These steps define the UI flow for uploading a user CV in skill.extraction.tool.ui.

## Goals
- Allow users to choose between manual creation and CV upload.
- Upload a CV file and parse it via the API.
- Prefill the UserModal with parsed data from the API response.
- Keep the UI minimal and consistent with current styles.

## API Usage
- POST /users/cv
  - Content-Type: multipart/form-data
  - Form field: file
  - Returns parsed data: { email, firstName, lastName, skills }

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.ui:
- src/views/HomeView.vue
- src/components/users/UserModal.vue
- src/composables/useUsers.ts
- src/models/users.ts

## Implementation Steps
1. Update user models:
   - Add a type for the CV parsing response (email, firstName, lastName, skills).
2. Extend `useUsers`:
   - Add `parseCv` method that posts multipart/form-data to `/users/cv`.
   - Return parsed response data and handle errors.
3. Update HomeView:
   - Replace the Create button with a dropdown action group.
   - Options: Manually, From CV.
   - Manually: open UserModal in create mode with empty values.
   - From CV: open a file picker, call `parseCv`, then open UserModal in create mode prefilled with response data.
4. Update UserModal:
   - Ensure it can accept and display initial values for email, firstName, lastName, and skills.
   - Keep validation consistent with existing create/update flow.

## UI Notes
- Follow the Vue 3 instructions from vuejs3.instructions.md.
- Keep dropdown minimal (no external UI library).
- Use native file input; hide it visually and trigger via button.
- Keep styling consistent with existing action buttons.

Ensure the project builds successfully after implementing the above steps.
