FROM mcr.microsoft.com/dotnet/sdk:10.0.101 AS server
WORKDIR /src
COPY . .
RUN dotnet publish samples/Shalimar.Crm/Shalimar.Crm.csproj -c Release -o /app

FROM oven/bun:1.5.0 AS bun
FROM node:22-bookworm-slim AS client
COPY --from=bun /usr/local/bin/bun /usr/local/bin/bun
WORKDIR /src
COPY . .
COPY --from=server /src/samples/Shalimar.Crm/Generated ./samples/Shalimar.Crm/Generated
RUN bun install --frozen-lockfile
RUN cd samples/Shalimar.Crm && bun install --frozen-lockfile && bun run build

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=server /app .
COPY --from=client /src/samples/Shalimar.Crm/wwwroot/dist ./wwwroot/dist
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Shalimar.Crm.dll"]
