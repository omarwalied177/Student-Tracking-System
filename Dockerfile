# Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY StudentTrackingSystem/ ./StudentTrackingSystem/
RUN dotnet restore StudentTrackingSystem/StudentTrackingSystem.sln
RUN dotnet publish StudentTrackingSystem/StudentTrackingSystem.Pl/StudentTrackingSystem.Pl.csproj \
    -c Release -o /app/publish --no-restore

# Run
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_ENVIRONMENT=Production
ENV Database__Provider=Sqlite
ENV SeedDemo__Enabled=true
EXPOSE 8080
# Render and most free hosts pass the port to listen on in PORT.
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet StudentTrackingSystem.Pl.dll"]
