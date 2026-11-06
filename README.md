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

### 2. Configurar Cadena de Conexión
En `src/HillyStore.Api/appsettings.json`:
```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=hillystoredb;Username=postgres;Password=tu_password"
}
```

### 3. Ejecutar la API
```bash
cd src/HillyStore.Api
dotnet run
```
* **Swagger UI:** `http://localhost:5000/swagger`
* **Credenciales Admin Iniciales (Sembradas automáticamente):**
  * **Email:** `admin@hillystore.com`
  * **Password:** `AdminHilly2026!` (o definida por la variable de entorno `ADMIN_DEFAULT_PASSWORD`)
