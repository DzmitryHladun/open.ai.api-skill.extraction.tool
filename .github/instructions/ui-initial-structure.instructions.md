# UI Initial Structure Instructions

These steps define the initial structure for the skill.extraction.tool.ui project using Vue 3 and TypeScript.

## Goals
- Create a Vue 3 app with Vite and TypeScript.
- Use Composition API with `<script setup>`.
- Prepare for state management with Pinia and routing with Vue Router.
- Keep the structure clean and ready for feature growth.

## Required Structure
Create or confirm the following paths exist:

- src/skill.extraction.tool.ui/
- src/skill.extraction.tool.ui/package.json
- src/skill.extraction.tool.ui/vite.config.ts
- src/skill.extraction.tool.ui/tsconfig.json
- src/skill.extraction.tool.ui/src/main.ts
- src/skill.extraction.tool.ui/src/App.vue
- src/skill.extraction.tool.ui/src/assets/
- src/skill.extraction.tool.ui/src/components/
- src/skill.extraction.tool.ui/src/views/
- src/skill.extraction.tool.ui/src/router/
- src/skill.extraction.tool.ui/src/stores/
- src/skill.extraction.tool.ui/src/composables/
- src/skill.extraction.tool.ui/src/styles/

## Project Setup Steps
1. Create the project with Vite using Vue + TypeScript.
2. Ensure `strict` is enabled in tsconfig.
3. Add Pinia and Vue Router dependencies.
4. Add a base layout in `App.vue` with a router view.
5. Create a simple home view in `src/views` and route it as `/`.
6. Add a global stylesheet in `src/styles` and import it from `main.ts`.
7. Add .gitignore entries for node_modules/, dist/, and .env files.

## Optional Baseline Files (when requested)
- Add ESLint and Prettier configuration for Vue 3.
- Add a `src/components/layout` folder with a basic shell layout.
- Add a `src/components/common` folder for shared UI elements.
- Add a `src/assets/logo.svg` placeholder.

## Notes
- Follow the Vue 3 instructions from vuejs3.instructions.md.
- Keep the initial UI minimal; no API calls by default.