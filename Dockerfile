# Imagem da API para o Render (o build roda nos servidores do Render; no PC não precisa de Docker).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY src/FutMoleque.Api/FutMoleque.Api.csproj src/FutMoleque.Api/
RUN dotnet restore src/FutMoleque.Api -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
# ReadyToRun: compila antes, para a API acordar mais rápido depois de dormir.
RUN dotnet publish src/FutMoleque.Api -c Release -r linux-x64 --self-contained false --no-restore \
    -p:PublishReadyToRun=true -p:UseAppHost=false -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "FutMoleque.Api.dll"]
