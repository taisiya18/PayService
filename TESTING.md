# Инструкция по тестированию системы

## Проверка доступности сервисов

### 1. Swagger UI

Все Swagger UI доступны по следующим адресам:

- **API Gateway**: http://localhost:5000/swagger
- **Orders Service**: http://localhost:5001/swagger  
- **Payments Service**: http://localhost:5002/swagger

### 2. Frontend

- **Frontend**: http://localhost:3000

### 3. RabbitMQ Management

- **RabbitMQ Management**: http://localhost:15672
  - Логин: `guest`
  - Пароль: `guest`

## Тестирование через Swagger

### Payments Service (http://localhost:5002/swagger)

1. **POST /api/accounts** - Создать счет
   ```json
   {
     "userId": "123e4567-e89b-12d3-a456-426614174000"
   }
   ```

2. **POST /api/accounts/{userId}/topup** - Пополнить счет
   ```json
   {
     "amount": 1000.00
   }
   ```

3. **GET /api/accounts/{userId}/balance** - Получить баланс

### Orders Service (http://localhost:5001/swagger)

1. **POST /api/orders** - Создать заказ
   ```json
   {
     "userId": "123e4567-e89b-12d3-a456-426614174000",
     "amount": 500.00,
     "description": "Тестовый заказ"
   }
   ```

2. **GET /api/orders/user/{userId}** - Получить список заказов

3. **GET /api/orders/{orderId}** - Получить заказ по ID

### API Gateway (http://localhost:5000/swagger)

API Gateway проксирует запросы к микросервисам:

- **POST /api/payments/accounts** - Создать счет
- **POST /api/payments/accounts/{userId}/topup** - Пополнить счет
- **GET /api/payments/accounts/{userId}/balance** - Получить баланс
- **POST /api/orders** - Создать заказ
- **GET /api/orders/user/{userId}** - Получить список заказов
- **GET /api/orders/{orderId}** - Получить заказ по ID

## Тестирование через Frontend

1. Откройте http://localhost:3000
2. Введите User ID (например: `123e4567-e89b-12d3-a456-426614174000`)
3. Нажмите "Создать счет"
4. Пополните счет (например, на 1000 руб.)
5. Создайте заказ (например, на 500 руб.)
6. Наблюдайте за изменением статуса заказа через WebSocket уведомления

## Проверка логов

```bash
# Логи всех сервисов
docker-compose logs -f

# Логи конкретного сервиса
docker-compose logs -f orders-service
docker-compose logs -f payments-service
docker-compose logs -f api-gateway
docker-compose logs -f frontend
```

## Проверка статуса контейнеров

```bash
docker-compose ps
```

Все контейнеры должны быть в статусе "Up" и "healthy" (для БД и RabbitMQ).

## Типичные проблемы

### Swagger не открывается

1. Проверьте, что контейнер запущен: `docker-compose ps`
2. Проверьте логи: `docker-compose logs api-gateway`
3. Убедитесь, что порт 5000 не занят другим приложением

### Frontend не работает

1. Проверьте логи: `docker-compose logs frontend`
2. Откройте консоль браузера (F12) для проверки ошибок
3. Убедитесь, что API Gateway доступен

### CORS ошибки

CORS настроен для всех сервисов. Если возникают проблемы:
1. Проверьте, что запросы идут на правильные порты
2. Проверьте логи сервисов на наличие CORS ошибок

