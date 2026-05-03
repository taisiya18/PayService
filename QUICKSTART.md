# Быстрый старт

## Запуск системы

1. Убедитесь, что Docker и Docker Compose установлены
2. Выполните команду:

```bash
docker-compose up -d
```

3. Дождитесь запуска всех сервисов (может занять 1-2 минуты)

## Проверка работоспособности

### 1. Проверка сервисов

- API Gateway: http://localhost:5000/swagger
- Orders Service: http://localhost:5001/swagger  
- Payments Service: http://localhost:5002/swagger
- Frontend: http://localhost:3000
- RabbitMQ Management: http://localhost:15672 (guest/guest)

### 2. Тестовый сценарий

1. Откройте фронтенд: http://localhost:3000
2. Введите User ID (например: `123e4567-e89b-12d3-a456-426614174000`)
3. Нажмите "Создать счет"
4. Пополните счет (например, на 1000 руб.)
5. Создайте заказ (например, на 500 руб.)
6. Наблюдайте за изменением статуса заказа через WebSocket уведомления

### 3. Проверка через API

#### Создание счета
```bash
curl -X POST http://localhost:5000/api/payments/accounts \
  -H "Content-Type: application/json" \
  -d '{"userId": "123e4567-e89b-12d3-a456-426614174000"}'
```

#### Пополнение счета
```bash
curl -X POST http://localhost:5000/api/payments/accounts/123e4567-e89b-12d3-a456-426614174000/topup \
  -H "Content-Type: application/json" \
  -d '{"amount": 1000.00}'
```

#### Создание заказа
```bash
curl -X POST http://localhost:5000/api/orders \
  -H "Content-Type: application/json" \
  -d '{
    "userId": "123e4567-e89b-12d3-a456-426614174000",
    "amount": 500.00,
    "description": "Тестовый заказ"
  }'
```

#### Проверка статуса заказа
```bash
curl http://localhost:5000/api/orders/{orderId}
```

## Остановка системы

```bash
docker-compose down
```

Для полной очистки (включая данные БД):

```bash
docker-compose down -v
```

## Логи

Просмотр логов всех сервисов:

```bash
docker-compose logs -f
```

Просмотр логов конкретного сервиса:

```bash
docker-compose logs -f payments-service
docker-compose logs -f orders-service
docker-compose logs -f api-gateway
```

## Устранение проблем

### Сервисы не запускаются

1. Проверьте, что порты 5000, 5001, 5002, 3000, 5433, 5434, 5672, 15672 свободны
2. Проверьте логи: `docker-compose logs`

### База данных не создается

1. Убедитесь, что PostgreSQL контейнеры запущены: `docker-compose ps`
2. Проверьте логи PostgreSQL: `docker-compose logs postgres-payments`

### RabbitMQ не работает

1. Проверьте доступность: http://localhost:15672
2. Проверьте логи: `docker-compose logs rabbitmq`

### WebSocket не подключается

1. Убедитесь, что Orders Service запущен
2. Проверьте CORS настройки в OrdersService/Program.cs
3. Проверьте логи: `docker-compose logs orders-service`

