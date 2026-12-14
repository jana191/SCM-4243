
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY ["RentalCreditsService/RentalCreditsService.csproj", "RentalCreditsService/"]
COPY ["RentalCreditsService/Protos/greet.proto", "RentalCreditsService/Protos/"]

RUN dotnet restore "RentalCreditsService/RentalCreditsService.csproj"

COPY . .

WORKDIR /src/RentalCreditsService

RUN dotnet publish "RentalCreditsService.csproj" \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 5290

ENV GRPC_PORT=5290

ENTRYPOINT ["dotnet", "RentalCreditsService.dll"]
