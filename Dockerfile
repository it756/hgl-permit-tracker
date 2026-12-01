
# ==========================================
# Stage 1: Build React frontend
# ==========================================
FROM node:22-alpine AS frontend-build

WORKDIR /frontend

# Install dependencies using the lockfile
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci

# Copy frontend source and build production assets
COPY frontend/ ./
RUN npm run build


# ==========================================
# Stage 2: Build .NET 9 API
# ==========================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS backend-build

WORKDIR /src

# Copy solution and project files
COPY . .

# Restore API dependencies
RUN dotnet restore "src/EmployeeVisaManagement.Api/EmployeeVisaManagement.Api.csproj"

# Publish API
RUN dotnet publish "src/EmployeeVisaManagement.Api/EmployeeVisaManagement.Api.csproj" \
    --configuration Release \
    --output /app/publish \
    --no-restore

# Copy React production files into ASP.NET Core wwwroot
COPY --from=frontend-build /frontend/dist /app/publish/wwwroot


# ==========================================
# Stage 3: Production runtime
# ==========================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final

WORKDIR /app

COPY --from=backend-build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "EmployeeVisaManagement.Api.dll"]
