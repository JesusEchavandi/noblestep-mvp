# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0.202 AS build
WORKDIR /src

# Copy csproj and restore dependencies
COPY NobleStep.Api.csproj ./
COPY NobleStep.Domain/NobleStep.Domain.csproj NobleStep.Domain/
COPY NobleStep.Application/NobleStep.Application.csproj NobleStep.Application/
COPY NobleStep.Infrastructure/NobleStep.Infrastructure.csproj NobleStep.Infrastructure/
RUN dotnet restore NobleStep.Api.csproj -p:NuGetAuditMode=all -p:NuGetAuditLevel=high -warnaserror:NU1903,NU1904

# Copy everything else and build
COPY . .
RUN dotnet publish NobleStep.Api.csproj -c Release -o /app/publish

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS runtime
WORKDIR /app

# Copy published app
COPY --from=build /app/publish .

# Expose port (Railway uses PORT env variable)
RUN mkdir -p /app/logs /var/lib/noblestep/keys /var/log/noblestep && chown -R app:app /app/logs /var/lib/noblestep /var/log/noblestep
USER app
EXPOSE 8080

# Run the application
# Use shell form to properly expand environment variables
CMD ["sh", "-c", "dotnet NobleStep.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]
