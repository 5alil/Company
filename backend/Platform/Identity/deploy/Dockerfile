# Build context: the solution root.
#   docker build -f Platform/Identity/deploy/Dockerfile -t identity-api .
# Outside development the service needs: ConnectionStrings__IdentityDb, Kafka__BootstrapServers, Identity__Issuer,
# Identity__LoginPageUrl, Identity__WebBffClient__ClientSecret and the signing/encryption certificates (Identity__Keys__*).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "Platform/Identity/src/Identity.Api/Identity.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Identity.Api.dll"]
