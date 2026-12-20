FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
RUN curl -SLO https://deb.nodesource.com/nsolid_setup_deb.sh
RUN chmod 500 nsolid_setup_deb.sh
RUN ./nsolid_setup_deb.sh 26
RUN apt-get install nodejs -y
WORKDIR /src
COPY . .
RUN dotnet restore "EthernaIndex.sln"
RUN dotnet build "EthernaIndex.sln" -c Release -o /app/build
RUN dotnet test --solution "EthernaIndex.sln" -c Release

FROM build AS publish
RUN dotnet publish "EthernaIndex.sln" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
EXPOSE 80
EXPOSE 443
COPY --from=publish /app/publish .
# Liveness of the process only: /livez depends on nothing else, and answers the localhost host only.
# A deployment where the index doesn't listen on http port 80 (ASPNETCORE_URLS) overrides the test.
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --retries=3 \
    CMD curl -fsS http://localhost:80/livez || exit 1
ENTRYPOINT ["dotnet", "EthernaIndex.dll"]