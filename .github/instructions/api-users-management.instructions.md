# Users Management Instructions

These steps define the expected Users Management feature for skill.extraction.tool.api.

## Goals
- Provide CRUD endpoints for users.
- Separate API, service, repository, and entity concerns.
- Use async APIs and cancellation tokens.
- Keep the design minimal and testable.

## Feature Scope
- User entity with basic fields: Id, Email, FirstName, LastName, CreatedAtUtc, UpdatedAtUtc.
- Endpoints: create, get by id, list, update, delete.
- Validation: required Email, FirstName, and LastName, Email format.
- Repository abstraction with in-memory implementation for initial setup.

## Required Files
Ensure these files exist under src/skill.extraction.tool.api:
- Entities/Users/User.cs
- Repositories/Users/IUserRepository.cs
- Services/Users/IUserService.cs
- Services/Users/UserService.cs
- Endpoints/Users/CreateUserEndpoints.cs
- Endpoints/Users/GetUserByIdEndpoints.cs
- Endpoints/Users/ListUsersEndpoints.cs
- Endpoints/Users/UpdateUserEndpoints.cs
- Endpoints/Users/DeleteUserEndpoints.cs
- Models/Users/CreateUserRequest.cs
- Models/Users/UpdateUserRequest.cs
- Models/Users/UserResponse.cs

## Implementation Steps
1. Define the User entity with the fields in Feature Scope. User entity should be an aggregate and contain any necessary validation logic for its invariants.
2. Add request/response models for create, update, and response payloads.
3. Add repository interface with async CRUD methods and cancellation tokens.
4. Leave the repository implementation for later.
5. Add service interface and implementation that performs validation and mapping.
6. Create API endpoints for each operation. Each endpoint should call the service layer and return appropriate HTTP status codes and responses based on the operation result. Each endpoint should also support cancellation tokens.
7. Register repository and service in Program.cs with DI.
8. Add minimal endpoint routing under /users.

## Endpoint Contracts
- POST /users: create user, returns 201 with UserResponse and Location header.
- GET /users/{id}: returns 200 with UserResponse or 404.
- GET /users: returns 200 with list of UserResponse.
- PUT /users/{id}: returns 200 with updated UserResponse or 404.
- DELETE /users/{id}: returns 204 or 404.

## Validation Rules
- Email, FirstName, and LastName are required and non-empty.
- Email must be valid format; reject with 400.
- Id is generated server-side as a GUID.

## Notes
- Do not add a database dependency in the initial version.
- Keep endpoints minimal and aligned with ASP.NET Core minimal APIs.

Ensure the project builds successfully after implementing the above steps.