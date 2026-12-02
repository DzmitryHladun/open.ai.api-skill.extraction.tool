# API User CV Uploading Instructions

These steps define the expected CV uploading and parsing functionality for skill.extraction.tool.api.

## Goals
- Accept CV uploads for a user.
- Extract email, first name, last name, and skills from the uploaded CV.
- Keep API, service, repository, and entity concerns separated.
- Use async APIs and cancellation tokens.

## Feature Scope
- Upload CV files (PDF only) via multipart/form-data.
- Extract fields: email, first name, last name, skills (string list).
- Validate extracted data (required email/first/last, skills optional).
- Return extracted data without persisting to the database.

## Required Files
Ensure these files exist or are updated under src/skill.extraction.tool.api:
- Endpoints/Users/UploadUserCvEndpoint.cs
- Models/Users/UploadUserCvResponse.cs
- Services/Users/IUserService.cs
- Services/Users/UserService.cs
- Services/CvParsing/ICvParser.cs
- Services/CvParsing/CvParser.cs
- Services/CvParsing/OpenAiOptions.cs

## Endpoint Contract
- POST /users/cv
  - Content-Type: multipart/form-data
  - Form field: file
  - Returns 200 with UploadUserCvResponse.

## Request/Response Models
- UploadUserCvResponse: { email: string, firstName: string, lastName: string, skills: string[] }

## Service Layer
- Add a method to IUserService and UserService to accept a CV upload and parse it.
- Validate file type and size (define a reasonable max size, ex: 5MB).
- Use ICvParser to extract fields from the file stream.
- Return extracted data in UploadUserCvResponse.

## CV Parsing Service
- ICvParser should expose a method that accepts a stream and file name and returns extracted data.
- CvParser should implement parsing logic via the OpenAI API and handle PDF files.
- Use a strict JSON response format with keys: email, firstName, lastName, skills.
- Trim the content sent to the model to a reasonable length to control token usage.
- Provide a deterministic temperature (0) for consistent extraction.
- Normalize email and trim names/skills.
- Deduplicate skills (case-insensitive).

## OpenAI Configuration
- Add an OpenAI settings section in appsettings.Development.json (local dev):
  - OpenAI:ApiKey
  - OpenAI:Model
  - OpenAI:BaseUrl
  - OpenAI:Temperature
- Register OpenAiOptions with options binding and use a typed HttpClient for CvParser.
- Use Bearer authentication with the API key.

## Repository Layer
- No repository changes required for this flow.

## Notes
- Keep endpoints minimal and aligned with ASP.NET Core minimal APIs.
- Use a documentation from the following source: https://developers.openai.com/api/docs/guides/pdf-files
- Ensure the project builds successfully after implementing the above steps.
