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

### 6. Ventas, inventario y fidelidad
Todas las rutas van bajo `/api/admin` y exigen sesión. El detalle de cada una está en Swagger.

| Ruta | Para qué |
|---|---|
| `POST /sales`, `GET /sales`, `GET /sales/{id}` | Registrar y consultar ventas |
| `POST /sales/{id}/payments`, `POST /sales/{id}/payments/{paymentId}/void` | Abonar y anular un abono |
| `POST /sales/{id}/cancel` | Anular la venta: devuelve existencias y sellos |
| `GET /receivables` | Quién debe, cuánto y desde cuándo |
| `PUT /products/{id}/stock`, `POST /products/{id}/stock/entries`, `POST /products/{id}/stock/exits`, `GET /products/{id}/stock/movements` | Contar, registrar entradas y salidas con su motivo y ver el historial |
| `PUT /products/{id}/offer`, `DELETE /products/{id}/offer` | Poner y quitar una oferta |
| `/customers`, `/customers/summary`, `/loyalty/settings` | Clientes (`?filter=Deben` o `TarjetaCompleta`), totales de deudas y tarjetas, y reglas de la tarjeta |

* **Existencias:** `quantity = null` significa "sin contar"; la prenda se comporta como antes y se puede vender sin descontar nada. Editar la prenda nunca cambia las existencias.
* **Entradas** (`reason`): `Compra`, `DevolucionCliente`, `Encontrada` u `Otro`. **Salidas:** `Danada`, `Perdida`, `UsoPropio`, `Regalo`, `DevolucionProveedor` u `Otro`. `Otro` exige una nota. Anular una venta ya devuelve sus prendas: no registres además una `DevolucionCliente`.
* **Ofertas:** en la API pública `price` es lo que se cobra hoy y `originalPrice` el precio normal. En el panel `price` es siempre el normal. Las fechas son días completos en hora de la tienda (UTC-4).
* **Fidelidad:** desactivada hasta configurarla en `PUT /loyalty/settings`. Cada venta pagada por completo da un sello, incluidas las de Shein. La recompensa no se combina con otro descuento sobre el total, pero sí con descuentos por prenda.
* **Reintentos:** envía el mismo `requestId` al repetir una venta o un abono y no se duplicará. Un `409` indica que otra petición cambió los datos.

### 7. Gastos, devoluciones y salud financiera
También bajo `/api/admin`:

| Ruta | Para qué |
|---|---|
| `GET /finance/summary?from=&to=` | Ventas, cobros, gastos, ganancia, gráfico, deudas e inventario, con el período anterior |
| `GET /finance/top-products`, `GET /finance/idle-products?days=60` | Lo más vendido y lo que no se mueve |
| `/expenses`, `/recurring-expenses` | Gastos y gastos fijos mensuales |
| `POST /sales/{id}/returns` | Devolver parte de una venta |
| `PUT /sales/{id}/items/{itemId}/cost` | Completar el costo de una prenda ya vendida; `GET /sales?missingCost=true` lista las que faltan |

* **Ganancia neta** = ventas − costo de lo vendido + abonos retenidos de ventas anuladas − gastos − mercancía perdida. La compra de mercancía no es un gasto: su costo se descuenta al venderla.
* **Vendido y cobrado no coinciden:** la venta cuenta el día en que se hizo; cada abono y reembolso, el día en que ocurrió. Una devolución corrige la venta original, también si es de un mes anterior.
* **Costos que faltan:** si `profitIsComplete` es `false`, la ganancia sale más alta de lo real y `missingCost` dice cuánto afecta.
* **Devoluciones:** primero reducen la deuda; solo se devuelve dinero si el cliente pagó de más. Una prenda dañada (`isDamaged`) queda como pérdida. Para devolver toda la venta, anúlala.
* **Gastos fijos:** se registran solos en su fecha (la API revisa cada hora) y recuperan los meses en que estuvo apagada. Pausarlos no genera los meses en pausa.

### 8. Pedidos web, encargos de Shein, caja y Excel

| Ruta | Para qué |
|---|---|
| `POST /api/orders` (pública) | Guardar el pedido antes de abrir WhatsApp |
| `/api/admin/web-orders` | Ver y rechazar pedidos. Para confirmar uno: `POST /sales` con su `webOrderId` |
| `/api/admin/shein-orders`, `/summary` | Encargos con su precio; cuántos hay en cada estado, atrasados y sin anticipo |
| `POST /shein-orders/purchase`, `POST /shein-orders/status` | Comprar o cambiar de estado uno o varios encargos |
| `GET /shein-purchases`, `POST /shein-purchases/{id}/status` | Compras a Shein con sus encargos; marcar que la compra completa va en camino o llegó |
| `/api/admin/cash`, `/movements`, `/closings` | Efectivo esperado, retiros y cierres |
| `GET /api/admin/exports/excel?from=&to=` | Libro con resumen, ventas, prendas, cobros, gastos, deudas e inventario |

* **Pedidos web:** no reservan existencias. Caducan a los 7 días y, si no llegan a venta, se borran a los 30 con los datos del cliente. Cada IP puede enviar 10 cada 10 minutos; si guardar falla, la página debe abrir WhatsApp igual.
* **Encargos:** el envío y los impuestos de una compra (`extraCost`) se reparten según el costo de cada prenda. Un encargo va tarde al pasar los `SheinMaxDays` de los ajustes.
* **Compras juntas:** mover una compra solo avanza los encargos que van por detrás. La entrega se marca por cliente, y si falta una prenda del paquete se cambia solo ese encargo.
* **Anular o devolver un encargo ya comprado** exige indicar si pasa al inventario, se pierde o Shein devolvió el dinero.
* **Caja:** cada período empieza con lo que quedó en el cierre anterior. Solo suma cobros, reembolsos y gastos en efectivo: la mercancía o los encargos pagados con dinero de la caja se anotan como `Salida` en `/cash/movements`. La diferencia es informativa y no cambia la ganancia.

### 9. Pruebas
```bash
dotnet test
```
Las pruebas de PostgreSQL se omiten salvo que definas `TEST_POSTGRES` con un servidor de pruebas. Crean y borran sus propias bases temporales:
```bash
TEST_POSTGRES="Host=localhost;Port=5432;Username=postgres;Password=<password>" dotnet test
```
GitHub Actions ejecuta todas las pruebas, busca paquetes vulnerables y arranca los contenedores de Docker en cada push a `main` y en cada pull request.

### 10. Estado del servicio
* `GET /health/live`: el proceso responde.
* `GET /health/ready`: la base de datos responde y no tiene migraciones pendientes; si no, devuelve 503.
