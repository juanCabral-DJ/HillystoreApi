# HillyStoreBackend · API REST (.NET 8 + Clean Architecture + Minimal APIs)

Backend oficial de **HillyStore** (Baní, República Dominicana). Implementa Clean Architecture, Minimal APIs, Entity Framework Core 8 con PostgreSQL, autenticación JWT Bearer y compresión de fotos a WebP.

---

## 🏛️ Estructura del Proyecto

* **`src/HillyStore.Domain`**: Entidades centrales (`Product`, `ProductSize`, `ProductImage`, `Category`, `StoreSettings`, `Faq`, `AdminUser`) y enums (`Audience`). Cero dependencias externas.
* **`src/HillyStore.Application`**: DTOs mapeados uno a uno con el Frontend, validadores FluentValidation, interfaces de infraestructura y manejo de excepciones.
* **`src/HillyStore.Infrastructure`**: Implementación de `AppDbContext` con EF Core, PostgreSQL / InMemory, servicio JWT, hashing BCrypt y procesador de imágenes SixLabors.ImageSharp (conversión a WebP a máx 1200px).
* **`src/HillyStore.Api`**: Pipeline Minimal APIs con Route Groups modulares (`/api/products`, `/api/categories`, `/api/settings`, `/api/faqs`, `/api/auth`, `/api/admin/*`), Swagger con botón de Bearer Token y CORS para Angular.

---

## 🚀 Requisitos y Ejecución

### 1. Requisitos
* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
* PostgreSQL 15+ (opcional: si no hay base de datos configurada, arranca en memoria para pruebas).

### 2. Configurar secretos
Los secretos no se guardan en el repositorio. En desarrollo, usa `user-secrets` desde `src/HillyStore.Api`:
```bash
dotnet user-secrets set "Jwt:Secret" "<mínimo 32 bytes aleatorios, p. ej. openssl rand -hex 32>"
dotnet user-secrets set "ADMIN_DEFAULT_EMAIL" "<correo para entrar al panel>"
dotnet user-secrets set "ADMIN_DEFAULT_PASSWORD" "<mínimo 12 caracteres>"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=hillystoredb;Username=postgres;Password=<tu_password>"
```
* Sin `Jwt:Secret` la API no arranca. Sin cadena de conexión solo arranca en desarrollo, con base en memoria.
* `ADMIN_DEFAULT_EMAIL` y `ADMIN_DEFAULT_PASSWORD` solo se usan para crear el primer administrador. Sin correo se usa `admin@hillystore.com`, que es público: define uno propio en producción.
* Para cambiar la contraseña después: `POST /api/auth/change-password`. Cierra todas las sesiones, incluida la actual. Las sesiones duran 1 día (`Jwt:ExpiryDays`).

### 3. Ejecutar la API
```bash
cd src/HillyStore.Api
dotnet run
```
* **Swagger UI (solo en desarrollo):** `http://localhost:5000/swagger`

### 4. Docker
```bash
cp .env.example .env   # completa los valores
docker compose up --build
```
`POSTGRES_PASSWORD` solo se aplica al crear el volumen. Si ya existe, cambia primero la contraseña con `ALTER USER postgres PASSWORD '...'`.

**Detrás de un proxy** (el servidor de HillyStoreUI, Render, Nginx...) indica las redes de tus proxies en formato CIDR. Sin esto, el límite de 10 intentos de login por minuto lo comparten todos los visitantes:
```bash
ForwardedHeaders__TrustedNetworks__0=10.0.0.0/8
ForwardedHeaders__TrustedNetworks__1=203.0.113.7/32   # IP de salida del frontend, si llega por internet
```
Incluye todos los saltos entre el visitante y la API, y solo redes que controles: a cualquiera de ellas se le cree la IP que envíe.

### 5. Base de datos y migraciones
La API crea la base si no existe y aplica las migraciones pendientes al arrancar.

Para cambiar el modelo, desde la raíz del repositorio (requiere `dotnet tool install -g dotnet-ef --version 8.0.34`):
```bash
dotnet ef migrations add <Nombre> -p src/HillyStore.Infrastructure -s src/HillyStore.Api -o Persistence/Migrations
```
**Bases creadas antes de usar migraciones:** haz un respaldo y ejecuta una sola vez el script que las adopta sin borrar datos. Hasta entonces la API registra un error y no toca el esquema.
```bash
pg_dump -U postgres -d hillystoredb -Fc -f respaldo.dump
psql -U postgres -d hillystoredb -v ON_ERROR_STOP=1 -f scripts/baseline-existing-database.sql
```

### 6. Pruebas
```bash
dotnet test
```
Las pruebas de PostgreSQL se omiten salvo que definas `TEST_POSTGRES` con un servidor de pruebas. Crean y borran sus propias bases temporales:
```bash
TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=<password>" dotnet test
```
GitHub Actions ejecuta todas las pruebas, busca paquetes vulnerables y arranca los contenedores de Docker en cada push a `main` y en cada pull request.

### 7. Estado del servicio
* `GET /health/live`: el proceso responde.
* `GET /health/ready`: la base de datos responde y no tiene migraciones pendientes; si no, devuelve 503.
