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

Key NuGet dependencies (versions pinned in the project files):

| Project | Package | Version |
|---|---|---:|
| RentalService | CoreWCF.Http | 1.9.2 |
| RentalService | CoreWCF.Primitives | 1.9.2 |
| RentalService | Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.16 |
| RentalService | Microsoft.AspNetCore.OpenApi | 10.0.16 |
| RentalService | Microsoft.AspNetCore.WebUtilities | 2.3.15 |
| RentalService | Google.Protobuf | 3.37.0 |
| RentalService | Grpc.Net.Client | 2.85.0 |
| RentalService | Grpc.Tools | 2.86.0 |
| RentalService | Microsoft.Bcl.Cryptography | 10.0.16 |
| RentalCreditsService | Grpc.AspNetCore | 2.64.0 |
| RentalService.Tests | Microsoft.NET.Test.Sdk | 17.14.1 |
| RentalService.Tests | xunit | 2.9.3 |
| RentalService.Tests | xunit.runner.visualstudio | 3.1.4 |
| RentalService.Tests | coverlet.collector | 6.0.4 |

The assignment-specific values are also stored in `assignment-config.json`.

External code and dependency sources:
- No third-party application source files are declared as copied into this repository.
- NuGet package sources are the official package publishers listed in the dependency table; generated gRPC types are produced from the repository's own `RentalCreditsService/Protos/greet.proto` contract by `Grpc.Tools`.
- .NET, ASP.NET Core, CoreWCF, gRPC, Docker and Kubernetes are used as frameworks and tools rather than copied source files.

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
│   ├── deploy.sh
│   ├── generate_jwt_tokens.py
│   └── Generate-JwtTokens.ps1
│
├── Evidence/
│   ├── API/
│   ├── Security/
│   ├── deployment/
│   ├── networking/
│   ├── pipeline/
│   └── testing/
├── docs/                         # Separate top-level documentation folder
│   ├── openapi.yaml
│   └── soap/
│       ├── AvailabilitySoap.wsdl
│       └── AvailabilitySoap-import.xml
├── assignment-config.json
├── .dockerignore
├── .gitignore
└── SCM-4243.slnx
```

The `Evidence/` folder contains test results, screenshots, and deployment/pipeline records. The `docs/` folder is a separate top-level folder (a sibling of `Evidence/`), not a subfolder inside it. It contains the OpenAPI specification and SOAP WSDL files.

## 6. Local Development Setup

Install:
- .NET 10 SDK
- Git

Create the JWT signing key first (see section 10), then restore and build:

```bash
dotnet restore SCM-4243.slnx
dotnet build SCM-4243.slnx
```

Start Service B:

```bash
dotnet run --project RentalCreditsService --launch-profile http
```

Start Service A in another terminal:

```bash
dotnet run --project RentalService --launch-profile http
```

Local development addresses:

- RentalService REST/SOAP/WebSocket: `http://localhost:5162`
- RentalCreditsService gRPC (h2c / HTTP/2): `http://localhost:5290`

The `http` launch profile for RentalCreditsService sets `GRPC_PORT=5290`, so Kestrel listens using HTTP/2 for the gRPC client.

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

OpenAPI documentation:
- Static specification with request and response examples: `docs/openapi.yaml`.
- At runtime in the Development environment: `http://localhost:5162/openapi/v1.json`.

To refresh the generated JSON after starting RentalService with its Development launch profile:

```bash
curl http://localhost:5162/openapi/v1.json -o docs/openapi.generated.json
```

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

The availability operation (`GetAvailability`) retrieves resource credit information through the gRPC service.

The runtime WSDL is available from `http://localhost:5162/AvailabilitySoap.svc?wsdl`. A captured WSDL export and its imported contract are stored in `docs/soap/AvailabilitySoap.wsdl` and `docs/soap/AvailabilitySoap-import.xml`.

The SOAP interface supports successful availability responses and SOAP Fault responses for invalid or unavailable requests (for example, when the Rental Credits Service cannot be reached).

## 9. WebSocket API

Endpoint:

```text
ws://localhost:5162/ws
```

The client subscribes to a resource using JSON.

Run the included client with the mode first and an optional resource ID second:

```bash
dotnet run --project RentalWebSocketClient -- valid 4243-R1
```

Use `invalid` or `missing` as the first argument to demonstrate rejected or absent tokens. The optional second argument selects the resource ID.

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

PUT and DELETE requests from authenticated non-admin users are rejected with HTTP 403. Requests without a valid token are rejected with HTTP 401.

JWT signing keys are stored outside the source repository using .NET User Secrets or runtime environment variables.

Create a signing key once and keep it outside the repository (the guard avoids overwriting an existing key):

```bash
[ -f "$HOME/.scm-4243-jwt-key" ] || openssl rand -base64 64 | tr -d '\n' > "$HOME/.scm-4243-jwt-key"
chmod 600 "$HOME/.scm-4243-jwt-key"
```

For local development, store the same value in .NET User Secrets (output hidden so the key is not printed):

```bash
dotnet user-secrets set "Jwt:Key" "$(tr -d '\r\n' < $HOME/.scm-4243-jwt-key)" --project RentalService > /dev/null
```

Generate local demonstration tokens (Admin and User, valid for 60 minutes, saved to the git-ignored `RentalService/.local-tokens/`).

Linux / Cloud Shell:

```bash
python3 scripts/generate_jwt_tokens.py
```

Windows (PowerShell):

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
- Rental request validation and the 1-to-4 rental-day boundary.
- Rental transaction creation, duplicate rejection, retrieval, update, and deletion.
- gRPC credit reservation, duplicate transactions, insufficient capacity, and overflow-sized requests.
- Credit adjustment on the same resource and across resources.
- Failed adjustment without balance changes, release, duplicate release, invalid inputs, and unknown resources.

The REST, SOAP, gRPC-failure, WebSocket, JWT and role demonstrations have evidence in the `Evidence/` directory (see section 15). Run the command above after the latest code changes to regenerate the full unit-test result.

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

Run both services on a shared Docker network. These commands use the existing signing key created in section 10:

```bash
docker network create scm-4243-net

docker run -d \
  --name rentalcreditsservice \
  --network scm-4243-net \
  scm-4243-rental-credits-service:1.0

JWT_KEY="$(cat "$HOME/.scm-4243-jwt-key")"

docker run -d \
  --name rentalservice \
  --network scm-4243-net \
  -p 5162:8080 \
  -e Grpc__Address="http://rentalcreditsservice:5290" \
  -e Jwt__Key="$JWT_KEY" \
  -e Jwt__Issuer="SCM-4243" \
  -e Jwt__Audience="SCM-4243-Clients" \
  scm-4243-rental-service:1.0

unset JWT_KEY
```

Service A communicates with Service B using the Docker service/container hostname `http://rentalcreditsservice:5290`.

The JWT key is supplied at runtime and is not included in either image. The Docker network keeps gRPC inter-service traffic on the private application network.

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

Minikube must be started with the Calico CNI (`scripts/deploy.sh` does this automatically when no cluster is running). If a cluster created with the default CNI already exists, recreate it:

```bash
minikube delete
minikube start --driver=docker --cni=calico
```

Access Service A from the host (matches the local addresses used above):

```bash
kubectl -n scm-4243 port-forward svc/rentalservice 5162:8080
```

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

A successful pipeline run confirms that its configured stages completed (tests, image builds, image loading, resource application, rollout checks). End-to-end REST → gRPC behaviour inside the cluster is demonstrated separately in the evidence listed in section 15.

## 15. Evidence and Testing Results

All evidence was captured on Minikube (Google Cloud Shell) after the final deployment.

| Task 7 requirement | Evidence |
|---|---|
| REST CRUD | `Evidence/testing/rest-crud.txt` |
| Business-rule boundaries (1-4 days, quantity) | `Evidence/testing/business-rules-and-capacity.txt`, xUnit tests |
| Insufficient capacity (HTTP 409) | `Evidence/testing/business-rules-and-capacity.txt` |
| Successful REST to gRPC reservation | `Evidence/testing/capacity-before.txt`, `rental-create-success.txt`, `capacity-after.txt` |
| gRPC failure (HTTP 503 / SOAP Fault) and unchanged state | `Evidence/testing/grpc-failure.txt` |
| SOAP response and SOAP Fault | `capacity-before.txt`, `grpc-failure.txt` |
| WebSocket notifications (created / updated / cancelled) | `Evidence/testing/websocket-notifications.txt` |
| WebSocket invalid token (HTTP 401) | `Evidence/testing/websocket-invalid-token.txt` |
| JWT rejection (401) and role restriction (403) | `Evidence/Security/jwt-and-roles-kubernetes.txt` |
| Individual demonstration (change, failing test, restore, passing test) | `Evidence/testing/individual-demo-change-and-fail.txt`, `individual-demo-restore-and-pass.txt` |
| Kubernetes networking diagnostics | `Evidence/networking/` (the post-Calico connectivity capture is incomplete; do not treat this folder alone as proof of end-to-end connectivity) |
| CI/CD execution logs | `Evidence/pipeline/` |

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

Repository visibility: Public

Submission note: The assignment brief requests a private repository. This repository is intentionally remaining public as requested, so the visibility setting does not match that submission instruction.

## 18. Cloud Shell Notes

- The deployment script starts Minikube with the Calico CNI (`--cni=calico`) when no cluster is running, finds the Calico node DaemonSet in its installed namespace, and waits for that DaemonSet rollout. A running Calico DaemonSet is a prerequisite check, not by itself proof that all Pod, DNS, and ClusterIP paths work. Use the API and SOAP integration evidence in section 15 for the demonstrated service calls.
- PowerShell is not available in Cloud Shell. For the Cloud Shell test runs, the demonstration JWT tokens were generated with an equivalent Python script (`scripts/generate_jwt_tokens.py`: same claims, HS256, same signing key).
- Tokens and signing keys are never committed.
- Both services keep their state in memory. Restarting the RentalCreditsService process resets R1/R2/R3 to their initial capacities from `assignment-config.json`; restarting RentalService clears its rental transaction list. For the Kubernetes credits service, use `kubectl rollout restart deployment/rentalcreditsservice -n scm-4243`.