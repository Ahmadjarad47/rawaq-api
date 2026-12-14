# RAWAQ API image. Build context = repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached until a project file or package version changes).
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Rawaq.Domain/Rawaq.Domain.csproj src/Rawaq.Domain/
COPY src/Rawaq.Application/Rawaq.Application.csproj src/Rawaq.Application/
COPY src/Rawaq.Infrastructure/Rawaq.Infrastructure.csproj src/Rawaq.Infrastructure/
COPY src/Rawaq.Api/Rawaq.Api.csproj src/Rawaq.Api/
RUN dotnet restore src/Rawaq.Api/Rawaq.Api.csproj

COPY src/ src/
RUN dotnet publish src/Rawaq.Api/Rawaq.Api.csproj -c Release --no-restore -o /app

# Full (non-alpine) runtime image: it ships ICU, needed for Arabic culture (InvariantGlobalization=false).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# QuestPDF (invoice and receipt PDFs) needs fontconfig on Linux; the fonts themselves are embedded in the assembly.
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

# Part 26: the warning-and-above log file (logs/rawaq-.log, relative to /app) must be writable by the non-root user; the apilogs volume mounts here.
# Part 15: the attachments (Files:Local:Root = data/files) live in /app/data/files; the apifiles volume mounts there.
RUN mkdir -p /app/logs /app/data/files && chown $APP_UID /app/logs /app/data/files
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Rawaq.Api.dll"]
