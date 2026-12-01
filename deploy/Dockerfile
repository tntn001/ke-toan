# Build web client
FROM node:22-bookworm-slim AS web
WORKDIR /src/client
COPY client/package*.json ./
RUN npm ci
COPY client/ ./
COPY docs/ /src/docs/
RUN npm run build

# Build API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src/server
COPY server/ ./
RUN dotnet publish src/KeToan.Api -c Release -o /out

# Runtime: API serves the web client from wwwroot. Tesseract (vie) for local OCR.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends tesseract-ocr tesseract-ocr-vie poppler-utils postgresql-client \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=api /out ./
COPY --from=web /src/client/dist ./wwwroot/
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "KeToan.Api.dll"]
