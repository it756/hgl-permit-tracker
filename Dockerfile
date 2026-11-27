
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy the complete solution, including all project references
COPY . .

# Restore dependencies
RUN dotnet restore "src/EmployeeVisaManagement.Api/EmployeeVisaManagement.Api.csproj"

# Publish the API
RUN dotnet publish "src/EmployeeVisaManagement.Api/EmployeeVisaManagement.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "EmployeeVisaManagement.Api.dll"]
