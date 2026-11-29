# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/TwoWatch/TwoWatch.csproj src/TwoWatch/
RUN dotnet restore src/TwoWatch/TwoWatch.csproj
COPY src/TwoWatch/ src/TwoWatch/
RUN dotnet publish src/TwoWatch/TwoWatch.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 DataDir=/data
RUN mkdir /data && chown $APP_UID /data
VOLUME /data
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "TwoWatch.dll"]
