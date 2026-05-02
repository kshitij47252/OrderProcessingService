# Order Processing Service

A production-quality backend microservice for e-commerce order management built with .NET 9, MongoDB, Redis, and RabbitMQ.

## Architecture

```
┌─────────────────────────────────────────────────┐
│                 API Layer                         │
│         (Controllers / HTTP Endpoints)           │
├─────────────────────────────────────────────────┤
│               Service Layer                      │
│    (Business Logic, Validation, Orchestration)   │
├──────────┬──────────────┬───────────────────────┤
│ MongoDB  │    Redis     │      RabbitMQ          │
│ (Data)   │  (Cache)     │    (Messaging)         │
└──────────┴──────────────┴───────────────────────┘
```

### Layering
- **Controllers** — HTTP request/response handling, status code mapping
- **Services** — Business rules, validation, orchestration
- **Repositories** — Data access abstraction over MongoDB
- **Infrastructure** — Redis caching, RabbitMQ messaging

## Quick Start

### Prerequisites
- Docker Desktop or **Podman Desktop** (with podman-compose)

### Run the entire stack
```bash
# With Docker
docker-compose up --build

# With Podman
podman-compose up --build
```

The API will be available at `http://localhost:5000`.  
Swagger UI: `http://localhost:5000/swagger`

### Run Unit Tests
```bash
dotnet test
```

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/orders` | Create a new order |
| GET | `/api/orders/{id}` | Get order by ID |
| PATCH | `/api/orders/{id}/status` | Update order status |
| GET | `/api/products` | List all products |
| GET | `/api/products/{id}` | Get product by ID |

### Example: Create Order
```json
POST /api/orders
{
  "items": [
    { "productId": "<product_id>", "quantity": 2 }
  ],
  "customerEmail": "customer@example.com",
  "shippingAddress": "123 Main St, City, State 12345"
}
```

### Example: Update Order Status
```json
PATCH /api/orders/{id}/status
{
  "status": "Confirmed"
}
```

## Design Decisions

### Order Status State Machine
```
Pending → Confirmed → Processing → Shipped → Delivered
  ↓           ↓
Cancelled  Cancelled
```
- Orders can only be cancelled from `Pending` or `Confirmed` states
- No backward transitions or state skipping allowed
- `Delivered` and `Cancelled` are terminal states

### Concurrency Safety
Stock reservation uses MongoDB's atomic `FindOneAndUpdate` with a condition filter (`stockQuantity >= requestedQuantity`). This prevents race conditions without requiring distributed locks.

### Caching Strategy
- **Product listings** cached for 2 minutes (high read frequency)
- **Individual products** cached for 5 minutes
- Cache invalidated after order creation (stock changes)
- Uses Redis via `IDistributedCache` abstraction

### Event-Driven Messaging
- **Exchange**: `order_events` (topic exchange, durable)
- **Queue**: `order_created` bound with routing key `order.created`
- Events contain full order context for downstream consumers
- Messages are persistent (survive broker restart)

### Error Handling
- `400 Bad Request` — validation errors (missing fields, invalid quantities)
- `404 Not Found` — resource doesn't exist
- `409 Conflict` — business rule violations (insufficient stock, invalid status transition)

## Project Structure
```
OrderProcessingService/
├── docker-compose.yml
├── Dockerfile
├── src/OrderProcessingService/
│   ├── Controllers/          # HTTP endpoints
│   ├── Models/               # Domain models & DTOs
│   ├── Services/             # Business logic & infrastructure
│   ├── Repositories/         # Data access layer
│   ├── Events/               # Event payloads
│   ├── Data/                 # Database seeding
│   └── Program.cs            # App configuration & DI
├── tests/OrderProcessingService.Tests/
│   └── Services/             # Unit tests with mocking
├── README.md
└── AI-USAGE.md
```

## Infrastructure Ports
| Service | Port |
|---------|------|
| API | 5000 |
| MongoDB | 27017 |
| Redis | 6379 |
| RabbitMQ | 5672 |
| RabbitMQ Management UI | 15672 |
