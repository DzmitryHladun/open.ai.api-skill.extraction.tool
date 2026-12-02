# API User Skills Instructions

These steps define the expected user skills functionality for skill.extraction.tool.api.

## Goals
- Add a skills collection to the user domain.
- Change an existing ListUsers, GetUserById, CreateUser, and UpdateUser endpoints to manage user skills.
- Keep API, service, repository, and entity concerns separated.
- Use async APIs and cancellation tokens.

## Feature Scope
- Each user has a collection of skills (strings).
- Skill names are case-insensitive and unique per user.
- Skills are trimmed and validated (non-empty, reasonable max length, ex: 128).

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.api:
- Entities/Users/User.cs
- Services/Users/IUserService.cs
- Services/Users/UserService.cs
- Repositories/Users/IUserRepository.cs
- Repositories/Users/UserRepository.cs
- Edpoints/Users/CreateUserEndpoint.cs
- Edpoints/Users/UpdateUserEndpoint.cs
- Edpoints/Users/ListUsersEndpoint.cs
- Edpoints/Users/GetUserByIdEndpoint.cs
- Models/Users/CreateUserRequest.cs
- Models/Users/UpdateUserRequest.cs
- Models/Users/UserResponse.cs

## Data Model
- Extend the User aggregate with a collection of skills.
- Enforce invariants inside the aggregate (unique, non-empty, trimmed, max length).

## Request/Response Models
- Extend CreateUserRequest and UpdateUserRequest to include a list of skills.
- Extend UserResponse to include the list of skills.

## Service Layer
- Update IUserService and UserService to handle skills in user creation, update, and retrieval.
- Ensure validation logic for skills is included in the service layer.
- When updating a user, replace the entire skills collection with the provided list (no partial updates for skills).

## Repository Layer
- Persist skills along with the user entity.
- Ensure skill order is stable (alphabetical or insertion order; pick one and be consistent).
- Use AsNoTracking for read-only queries.
- Add migration to update the database schema for skills if using a relational database.

## Notes
- Keep endpoints minimal and aligned with ASP.NET Core minimal APIs.
- Use cancellation tokens for all async operations.
- Ensure the project builds successfully after implementing the above steps.
