# Consultez https://aka.ms/customizecontainer pour savoir comment personnaliser votre conteneur de débogage et comment Visual Studio utilise ce Dockerfile pour générer vos images afin d’accélérer le débogage.

# Cet index est utilisé lors de l’exécution à partir de VS en mode rapide (par défaut pour la configuration de débogage)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# Cette phase est utilisée pour générer le projet de service
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Sopal.Audit/Sopal.Audit.csproj", "Sopal.Audit/"]
COPY ["Sopal.Performance/Sopal.Performance.csproj", "Sopal.Performance/"]
COPY ["SopalTrace.Api/SopalTrace.Api.csproj", "SopalTrace.Api/"]
COPY ["SopalTrace.Application/SopalTrace.Application.csproj", "SopalTrace.Application/"]
COPY ["SopalTrace.Domain/SopalTrace.Domain.csproj", "SopalTrace.Domain/"]
COPY ["SopalTrace.Infrastructure/SopalTrace.Infrastructure.csproj", "SopalTrace.Infrastructure/"]
RUN dotnet restore "./SopalTrace.Api/SopalTrace.Api.csproj"
COPY . .
WORKDIR "/src/SopalTrace.Api"
RUN dotnet build "./SopalTrace.Api.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Cette étape permet de publier le projet de service à copier dans la phase finale
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./SopalTrace.Api.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Cette phase est utilisée en production ou lors de l’exécution à partir de VS en mode normal (par défaut quand la configuration de débogage n’est pas utilisée)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Dossier des journaux (Serilog) appartenant à l'utilisateur non root de l'image : un volume monté ici en hérite.
USER root
RUN mkdir -p /app/logs && chown $APP_UID /app/logs
# Connexion Windows (Kerberos) sous Linux : bibliothèque GSSAPI du MIT utilisée par le gestionnaire Negotiate.
# Le keytab du compte de service est monté au démarrage (KRB5_KTNAME) ; rien n'est actif sans Auth__Windows__Active=true.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
ENTRYPOINT ["dotnet", "SopalTrace.Api.dll"]