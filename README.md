# SCM-4243 – Equipment Rental & Rental Credits System

## 1. Project Overview

This project implements a distributed Equipment Rental System using two independently runnable microservices.

- **Service A – RentalService:** Manages rental transactions and exposes REST, SOAP, and WebSocket APIs.
- **Service B – RentalCreditsService:** Manages resource credits and exposes a gRPC API.

The system uses .NET 10 and supports inter-service communication through gRPC.

## 2. Assignment Configuration

| Item | Value |
|---|---|
| Assignment Number | 4243 |
| Project | Equipment Rental / Rental Credits |
| Initial Resource R1 | 4263 credits |
| Initial Resource R2 | 4268 credits |
| Initial Resource R3 | 4273 credits |
| Business Rule | Rental days must be between 1 and 4 |
| Credit Calculation | Quantity × Rental Days |

A rental request reserves credits from the corresponding resource.

## 3. System Architecture

### Service A – RentalService

Responsibilities:
- Create rental transactions.
- Retrieve rental transactions.
- Update rental transactions.
- Cancel rental transactions.
- Expose SOAP availability operations.
- Broadcast real-time WebSocket notifications.
- Validate JWT access tokens and user roles.

### Service B – RentalCreditsService

Responsibilities:
- Manage resource availability.
- Reserve rental credits.
- Adjust reserved credits.
- Release credits when rentals are cancelled.
- Reject invalid requests and insufficient capacity.

### Communication

| Communication | Protocol |
|---|---|
| Client → Service A | REST / HTTP |
| Client → Service A | SOAP 1.1 |
| Client → Service A | WebSocket |
| Service A → Service B | gRPC / HTTP2 |

## 4. Technologies and Dependencies

- C# / .NET 10
- ASP.NET Core Web API
- gRPC and Protocol Buffers
- CoreWCF / SOAP 1.1
- WebSocket
- JWT Authentication and Authorization
- xUnit
- Docker
- Kubernetes
- Minikube
- Git and GitHub
- Bash automation

Package versions are recorded in the project `.csproj` files.

## 5. Project Structure

```text
SCM-4243/
│
├── RentalService/
│   ├── Controllers/
│   ├── Models/
│   ├── Services/
│   ├── SOAP/
│   ├── Dockerfile
│   └── Program.cs
│
├── RentalCreditsService/
│   ├── Protos/
│   ├── Dockerfile
│   └── Program.cs
│
├── RentalCreditsClient/
│
├── RentalWebSocketClient/
│
├── RentalService.Tests/
│
├── k8s/
│
├── scripts/
│
├── Evidence/
│
├── .dockerignore
├── .gitignore
└── SCM-4243.slnx
```

## 6. Local Development Setup

Install:
- .NET 10 SDK
- Git

Restore and build:

```bash
dotnet restore SCM-4243.slnx
dotnet build SCM-4243.slnx
```

Start Service B:

```bash
dotnet run --project RentalCreditsService
```

Start Service A in another terminal:

```bash
dotnet run --project RentalService --launch-profile http
```

Local development addresses:

- RentalService: `http://localhost:5162`
- RentalCreditsService gRPC: `http://localhost:5290`

## 7. REST API

Base URL:

```text
http://localhost:5162/api/rentals
```

Supported operations:

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/rentals` | Create a rental |
| GET | `/api/rentals/{id}` | Retrieve a rental |
| PUT | `/api/rentals/{id}` | Update a rental |
| DELETE | `/api/rentals/{id}` | Cancel a rental |

Example POST request:

```json
{
  "resourceId": "4243-R1",
  "quantity": 1,
  "rentalDays": 1
}
```

## 8. SOAP API

SOAP endpoint:

```text
/AvailabilitySoap.svc
```

The availability operation retrieves resource credit information through the gRPC service.

The SOAP interface supports successful availability responses and SOAP Fault responses for invalid or unavailable requests.

## 9. WebSocket API

Endpoint:

```text
ws://localhost:5162/ws
```

The client subscribes to a resource using JSON.

The server acknowledges subscriptions and broadcasts notifications after successful rental operations.

Supported event types:
- `created`
- `updated`
- `cancelled`

Events contain the transaction ID, resource ID, event type, and remaining capacity.

## 10. API Security

The REST API and WebSocket handshake use signed JWT access tokens.

The server validates:
- Token signature
- Expiration
- Issuer
- Audience

Authorization roles:

| Role | Permissions |
|---|---|
| Admin | POST, GET, PUT, DELETE |
| User | POST, GET |

PUT and DELETE requests from authenticated non-admin users are rejected with HTTP 403.

JWT signing keys are stored outside the source repository using .NET User Secrets or runtime environment variables.

Generate local demonstration tokens:

```powershell
.\scripts\Generate-JwtTokens.ps1
```

Never commit tokens or signing keys.

## 11. Automated Tests

Run the unit tests:

```bash
dotnet test RentalService.Tests/RentalService.Tests.csproj -c Release
```

The current unit tests cover:
- Rental request validation.
- Quantity and rental-day boundaries.
- Rental transaction creation.
- Duplicate transaction rejection.
- Transaction retrieval.
- Transaction updates.
- Transaction deletion.

Additional API demonstrations and test evidence are stored in the `Evidence/` directory.

## 12. Docker Deployment

Build the Service B image:

```bash
docker build \
  -f RentalCreditsService/Dockerfile \
  -t scm-4243-rental-credits-service:1.0 \
  .
```

Build the Service A image:

```bash
docker build \
  -f RentalService/Dockerfile \
  -t scm-4243-rental-service:1.0 \
  .
```

Run both services on a shared Docker network.

Service A communicates with Service B using the Docker service/container hostname:

```text
http://rentalcreditsservice:5290
```

The JWT key must be supplied at runtime and must not be included in the Docker images.

## 13. Kubernetes Deployment

The application is deployed to a local Minikube cluster.

Namespace:

```text
scm-4243
```

Apply the namespace:

```bash
kubectl apply -f k8s/namespace.yaml
```

Create the JWT Secret:

```bash
kubectl create secret generic rental-jwt \
  --namespace scm-4243 \
  --from-file=Jwt__Key="$HOME/.scm-4243-jwt-key"
```

Deploy the application:

```bash
kubectl apply -f k8s/
```

Check the deployed resources:

```bash
kubectl get pods,deployments,services -n scm-4243
```

Service B is exposed internally through a ClusterIP service on port 5290.

Service A is exposed internally through a ClusterIP service on port 8080.

The Kubernetes setup includes Deployments, Services, a Namespace, and a Kubernetes Secret.

## 14. CI/CD Pipeline

The project includes an automated deployment script:

```text
scripts/deploy.sh
```

Run it manually:

```bash
./scripts/deploy.sh
```

The pipeline performs:
1. Git commit validation.
2. Automated testing.
3. Docker image builds.
4. Minikube image loading.
5. Kubernetes configuration and Secret application.
6. Deployment updates.
7. Deployment verification.

The script stops on failure and records its execution log under:

```text
Evidence/pipeline/
```

A manual pipeline trigger is used for the local deployment environment.

## 15. Evidence and Testing Results

The `Evidence/` directory contains available screenshots and execution logs for API, security, Docker, Kubernetes, and pipeline demonstrations.

## 16. Security Notes

- Do not commit JWT signing keys.
- Do not commit generated access tokens.
- Keep local `.env` files and private configuration outside Git.
- Use Kubernetes Secrets for runtime credentials.
- Keep SOAP and gRPC internal to the application environment.
- Use local development protocols only in an isolated development environment.

## 17. Repository

GitHub Repository:

https://github.com/jana191/SCM-4243

Repository visibility: Private

## Cloud Shell notes

- The deployment script starts Minikube with the Calico CNI (`--cni=calico`). With the default CNI on Cloud Shell, Pod-to-Pod traffic worked but Service ClusterIP and DNS traffic timed out, so gRPC calls through the Kubernetes Service failed.
- PowerShell is not available in Cloud Shell. For the Cloud Shell test runs, the demonstration JWT tokens were generated with an equivalent Python script (same claims, HS256, same signing key).
- Tokens and signing keys are never committed.
