FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Epistle.csproj ./
COPY Client/Client.csproj ./Client/
RUN dotnet restore Epistle.csproj

COPY . .
RUN dotnet publish Epistle.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish .
COPY --from=build /src/database ./database
RUN mkdir -p /app/.data-protection-keys

EXPOSE 8080
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet Epistle.dll"]
