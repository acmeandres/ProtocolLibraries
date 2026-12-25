# Axl.Base.Http

High-performance HTTP client library designed for .NET Framework 4.5.2+ environments. Features automatic Bearer token management, in-memory token encryption, connection pooling, native file upload support, and a fluent Builder pattern.

## Features

- **Fluent Builder (`HttpServiceBuilder`)**: Declarative configuration for URLs, timeouts, headers, and authentication.
- **In-Memory Token Security**: Tokens and API keys are automatically encrypted in RAM via `MachineInfo.Hash(32)` to prevent plain-text exposure in memory dumps.
- **Multiple Authentication Modes**:
  - `None`: Anonymous access.
  - `BearerToken`: Static Bearer token.
  - `ApiKeyHeader`: API key headers (e.g. `X-API-KEY` or `ApiKey`).
  - `AutoLogin`: Dynamic credential exchange via endpoint with automatic token renewal.
- **Dynamic Field Mapping**: Configurable custom keys for request payloads and authentication responses.
- **Connection Pooling**: Uses a shared `HttpClient` instance to prevent socket exhaustion.
- **Developer Mode**: Option to bypass SSL certificate validation during local testing.
- **File Management**: File upload support via `MultipartFormDataContent`.
- **Generic CRUD Engine**: Simplified methods for GET, POST, PUT, PATCH, and DELETE.

## Configuration & Builder Pattern

### Using `HttpServiceBuilder` (Recommended)

```csharp
using Axl.Base.Http.Models;
using Axl.Base.Http.Services;

// 1. Static Bearer Token (Securely encrypted in memory)
var http = HttpServiceBuilder.Create()
    .WithBaseUrl("https://api.yoursite.com/")
    .WithTimeout(30)
    .WithBearerToken("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...")
    .AllowSelfSignedCertificates(true)
    .Build();

// 2. API Key Header
var httpApiKey = HttpServiceBuilder.Create()
    .WithBaseUrl("https://api.yoursite.com/")
    .WithApiKey("X-API-KEY", "secret_api_key_value")
    .Build();

// 3. Automatic Login with Dynamic Token Renewal
var httpAuto = HttpServiceBuilder.Create()
    .WithBaseUrl("https://api.yoursite.com/")
    .WithAutoLogin(
        username: "admin", 
        password: "secret_password",
        authEndpoint: "/api/auth/login",
        userField: "username",
        passwordField: "password",
        tokenKey: "access_token",
        expirationKey: "expires_in"
    )
    .WithHeader("X-Custom-Trace", "Schneider_OT")
    .Build();
```

---

## Basic Usage

### Connectivity Test
Quickly verifies if the server is reachable:

```csharp
var health = await http.CheckAsync();
if (health.IsSuccess && health.Value) {
    // Server responded successfully
}
```

### Generic CRUD Operations

```csharp
// GET
var result = await http.GetAsync<MyModel>("api/data/1");

// POST
var result = await http.PostAsync<MyReq, MyRes>("api/data", payload);

// PUT / PATCH
await http.PutAsync<MyReq, object>("api/data/1", updatePayload);
await http.PatchAsync<MyReq, object>("api/data/1", partialPayload);

// DELETE
var deleted = await http.DeleteAsync("api/data/1");
```

---

## File Uploads

### Native Upload (Multipart)
Recommended for large files. Uses `MultipartFormDataContent` internally:

```csharp
var result = await http.UploadFileAsync("C:\\temp\\file.pdf", "api/upload");
```

---

## Technical Details

### Token Expiration Handling
The service handles the `ExpirationKey` field in multiple format variations:
1. **Relative Seconds**: (e.g. `3600`) Expires in N seconds from current time.
2. **Unix Timestamp (s/ms)**: (e.g. `1714856400`) Universal epoch timestamp.
3. **ISO Date**: (e.g. `"2024-05-04T20:00:00Z"`) Absolute date.

### Security Standards
Tokens and API keys provided via `HttpServiceBuilder` are encrypted in memory upon ingestion. The service only decrypts the credentials temporarily when creating the HTTP headers, ensuring compliance with memory security standards.

---
*Version: 1.1.8*
