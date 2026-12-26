FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json .
COPY MiniMart.Web/MiniMart.Web.csproj MiniMart.Web/
RUN dotnet restore MiniMart.Web/MiniMart.Web.csproj
COPY MiniMart.Web/ MiniMart.Web/
RUN dotnet publish MiniMart.Web/MiniMart.Web.csproj -c Release --no-restore -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "MiniMart.Web.dll"]
