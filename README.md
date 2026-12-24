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
dotnet user-secrets set "ADMIN_DEFAULT_PASSWORD" "<mínimo 12 caracteres>"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=hillystoredb;Username=postgres;Password=<tu_password>"
```
* Sin `Jwt:Secret` la API no arranca. Sin cadena de conexión solo arranca en desarrollo, con base en memoria.
* `ADMIN_DEFAULT_PASSWORD` solo se usa para crear el primer administrador (`admin@hillystore.com`). Para cambiarla después: `POST /api/auth/change-password`.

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

### 5. Pruebas
```bash
dotnet test
```
