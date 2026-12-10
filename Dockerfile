# Image de production d'Aoun Auto : l'API sert aussi l'appli PWA du gérant (Blazor WebAssembly).
# Construite par GitHub Actions (voir .github/workflows/deploiement.yml) pour serveur x86-64.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS construction
WORKDIR /src
COPY Directory.Build.props AounAuto.slnx ./
COPY src/ src/
RUN dotnet publish src/AounAuto.Api -c Release -o /app --nologo

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=construction /app ./
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    TZ=Africa/Tunis
EXPOSE 8080
# Dossier des clés ASP.NET Core (volume Docker) : il doit appartenir à l'utilisateur app.
# Idem pour le dossier des photos d'inspection (volume Docker « photos »).
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys /home/app/photos && chown -R $APP_UID /home/app/.aspnet /home/app/photos
# Utilisateur sans droits d'administration, fourni par l'image Microsoft.
USER $APP_UID
ENTRYPOINT ["dotnet", "AounAuto.Api.dll"]
