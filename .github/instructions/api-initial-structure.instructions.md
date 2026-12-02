# Initial Structure Instructions

These steps define the expected initial structure for the skill.extraction.tool.api project.

## Goals
- Keep the solution and projects under src.
- Use net8.0 target framework.
- Use clear, minimal starter layout ready for expansion.

## Required Structure
Create or confirm the following paths exist:

- src/skill.extraction.tool.sln
- src/skill.extraction.tool.api/
- src/skill.extraction.tool.api/skill.extraction.tool.api.csproj

## Project Setup Steps
1. Ensure the solution file is located at src/skill.extraction.tool.sln.
2. Ensure the class library project exists at src/skill.extraction.tool.api.
3. Ensure the project targets net8.0.
4. Add the project to the solution if not already present.

## Setup Initial Files and Folders
- Add a folder Endpoints, subfolder Users and an empty CreateUserEndpoints.cs file under src/skill.extraction.tool.api for future API endpoints.
- Add a folder Services, subfolder Users and an empty UserService.cs file under src/skill.extraction.tool.api for future service implementations.
- Add a folder Entities, subfolder Users and an empty User.cs file under src/skill.extraction.tool.api for future data models.
- Add a folder Repositories, subfolder Users and an empty UserRepository.cs file under src/skill.extraction.tool.api for future data access implementations.
- Add the Program.cs file with a minimal setup for an ASP.NET Core Web API application under src/skill.extraction.tool.api.
- Add the necessary NuGet packages for ASP.NET Core Web API development, such as Microsoft.AspNetCore.App, to the project file.
- Remove a default Class1.cs file if it exists to maintain a clean structure.
- Add gitignore entries for bin/, obj/, and .vs/ folders to the .gitignore file in the src directory.

Ensure the project builds successfully with the initial setup.