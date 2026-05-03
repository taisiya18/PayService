# Gozon Shop - Микросервисная архитектура

Система интернет-магазина с микросервисной архитектурой, реализующая функционал работы с заказами и платежами.

## Архитектура

Система состоит из следующих компонентов:

1. **Payments Service** - сервис для работы с платежами и счетами пользователей
2. **Orders Service** - сервис для работы с заказами
3. **API Gateway** - шлюз для маршрутизации запросов
4. **Frontend** - веб-интерфейс на React
5. **RabbitMQ** - брокер сообщений для асинхронной коммуникации
6. **PostgreSQL** - базы данных для каждого сервиса

## Функциональность

### Payments Service

- Создание счета для пользователя (не более одного счета на пользователя)
- Пополнение счета
- Просмотр баланса счета
- Обработка платежей за заказы с гарантией exactly-once семантики

### Orders Service

- Создание заказа (асинхронно запускает процесс оплаты)
- Просмотр списка заказов пользователя
- Просмотр статуса заказа
- WebSocket уведомления об изменении статуса заказа

## Паттерны и гарантии

### Transactional Outbox

- **Orders Service**: При создании заказа в одной транзакции создается заказ и сообщение в outbox для отправки в очередь
- **Payments Service**: После обработки платежа создается сообщение в outbox для отправки статуса оплаты

### Transactional Inbox

- **Payments Service**: Полученные сообщения сохраняются в inbox перед обработкой, обеспечивая гарантию доставки

### Exactly-Once семантика

- Обеспечивается через идемпотентную обработку платежей по OrderId
- Используется атомарное списание денег (Compare and Swap) для предотвращения race conditions

## Запуск системы

### Требования

- Docker и Docker Compose
- .NET 8.0 SDK (для локальной разработки)

### Запуск через Docker Compose

```bash
docker-compose up -d
```

После запуска будут доступны следующие сервисы:

- **API Gateway**: http://localhost:5000
- **Orders Service**: http://localhost:5001
- **Payments Service**: http://localhost:5002
- **Frontend**: http://localhost:3000
- **RabbitMQ Management**: http://localhost:15672 (guest/guest)

### Swagger документация

- API Gateway: http://localhost:5000/swagger
- Orders Service: http://localhost:5001/swagger
- Payments Service: http://localhost:5002/swagger

## API Endpoints

### Payments Service

- `POST /api/accounts` - Создать счет
- `POST /api/accounts/{userId}/topup` - Пополнить счет
- `GET /api/accounts/{userId}/balance` - Получить баланс

### Orders Service

- `POST /api/orders` - Создать заказ
- `GET /api/orders/user/{userId}` - Получить список заказов пользователя
- `GET /api/orders/{orderId}` - Получить заказ по ID
- WebSocket: `/orderhub` - Подключение для получения уведомлений о статусе заказов

## Примеры использования

### Создание счета

```bash
curl -X POST http://localhost:5000/api/payments/accounts \
  -H "Content-Type: application/json" \
  -d '{"userId": "123e4567-e89b-12d3-a456-426614174000"}'
```

### Пополнение счета

```bash
curl -X POST http://localhost:5000/api/payments/accounts/123e4567-e89b-12d3-a456-426614174000/topup \
  -H "Content-Type: application/json" \
  -d '{"amount": 1000.00}'
```

### Создание заказа

```bash
curl -X POST http://localhost:5000/api/orders \
  -H "Content-Type: application/json" \
  -d '{
    "userId": "123e4567-e89b-12d3-a456-426614174000",
    "amount": 500.00,
    "description": "Новогодний подарок"
  }'
```

## Технологии

- **Backend**: ASP.NET Core 8.0, C#
- **Frontend**: React, TypeScript, Vite
- **Database**: PostgreSQL
- **Message Queue**: RabbitMQ
- **WebSocket**: SignalR
- **Containerization**: Docker, Docker Compose

## Структура проекта

```
.
├── PaymentsService/          # Микросервис платежей
├── OrdersService/            # Микросервис заказов
├── ApiGateway/               # API Gateway
├── Frontend/                 # React фронтенд
└── docker-compose.yml       # Конфигурация Docker Compose
```

## Разработка

### Локальная разработка

Для локальной разработки можно запустить сервисы отдельно:

```bash
# Payments Service
cd PaymentsService
dotnet run

# Orders Service
cd OrdersService
dotnet run

# API Gateway
cd ApiGateway
dotnet run
```

### Тестирование

Для тестирования используйте Swagger UI или Postman коллекцию (можно экспортировать из Swagger).

## Примечания

- При создании заказа автоматически запускается процесс оплаты через очередь сообщений
- Статусы заказа: NEW, FINISHED, CANCELLED
- WebSocket уведомления отправляются при изменении статуса заказа
- Система обеспечивает гарантию доставки сообщений через Transactional Outbox/Inbox паттерны

