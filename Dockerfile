# syntax=docker/dockerfile:1
FROM --platform=$BUILDPLATFORM node:26-alpine AS frontend
WORKDIR /build
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend ./frontend
RUN npm run build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS backend
ARG VERSION=0.0.0-dev
WORKDIR /build
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Miarr/Miarr.csproj src/Miarr/
RUN dotnet restore src/Miarr/Miarr.csproj
COPY src ./src
RUN dotnet publish src/Miarr/Miarr.csproj -c Release --no-restore -o /app -p:Version=${VERSION} && mkdir /config

# Chiseled image: no shell, no package manager, non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=backend /app ./
COPY --from=frontend /build/_output/UI ./wwwroot
COPY --from=backend --chown=1654:1654 /config /config
ENV MIARR__DATAFOLDER=/config
ENV ASPNETCORE_HTTP_PORTS=8586
USER 1654:1654
VOLUME /config
EXPOSE 8586
ENTRYPOINT ["dotnet", "Miarr.dll"]
