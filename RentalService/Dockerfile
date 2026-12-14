
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY ["RentalService/RentalService.csproj", "RentalService/"]
COPY ["RentalCreditsService/Protos/greet.proto", "RentalCreditsService/Protos/"]

RUN dotnet restore "RentalService/RentalService.csproj"

COPY . .

WORKDIR /src/RentalService

RUN dotnet publish "RentalService.csproj" \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "RentalService.dll"]
