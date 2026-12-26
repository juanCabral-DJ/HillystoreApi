# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app

# Copiar solución y proyectos para restaurar dependencias
COPY HillyStore.sln ./
COPY src/HillyStore.Domain/HillyStore.Domain.csproj src/HillyStore.Domain/
COPY src/HillyStore.Application/HillyStore.Application.csproj src/HillyStore.Application/
COPY src/HillyStore.Infrastructure/HillyStore.Infrastructure.csproj src/HillyStore.Infrastructure/
COPY src/HillyStore.Api/HillyStore.Api.csproj src/HillyStore.Api/

RUN dotnet restore src/HillyStore.Api/HillyStore.Api.csproj

# Copiar todo el código fuente y compilar
COPY . .
WORKDIR /app/src/HillyStore.Api
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

# Arranca como root solo para dar a 'app' permiso sobre las fotos (los volúmenes se montan como root);
# la API corre siempre como 'app', sin privilegios.
ENTRYPOINT ["sh", "-c", "mkdir -p wwwroot/uploads/products && chown -R app:app wwwroot/uploads && exec setpriv --reuid=app --regid=app --clear-groups --no-new-privs env HOME=/home/app dotnet HillyStore.Api.dll"]
