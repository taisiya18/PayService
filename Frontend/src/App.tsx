import React, { useState, useEffect } from 'react'
import axios from 'axios'
import * as signalR from '@microsoft/signalr'
import { ToastContainer, toast } from 'react-toastify'
import 'react-toastify/dist/ReactToastify.css'
import './index.css'

const API_BASE_URL = import.meta.env.VITE_API_URL || (window.location.hostname === 'localhost' ? 'http://localhost:5000/api' : '/api')
const WS_URL = import.meta.env.VITE_WS_URL || (window.location.hostname === 'localhost' ? 'http://localhost:5001' : window.location.origin.replace(':3000', ':5001'))

interface Account {
  id: string
  userId: string
  balance: number
  createdAt: string
}

interface Order {
  id: string
  userId: string
  amount: number
  description: string
  status: string
  createdAt: string
  updatedAt: string
}

function App() {
  const [userId, setUserId] = useState<string>('')
  const [account, setAccount] = useState<Account | null>(null)
  const [orders, setOrders] = useState<Order[]>([])
  const [topUpAmount, setTopUpAmount] = useState<string>('')
  const [orderAmount, setOrderAmount] = useState<string>('')
  const [orderDescription, setOrderDescription] = useState<string>('')
  const [socket, setSocket] = useState<any>(null)

  useEffect(() => {
    if (!userId) return

    // Подключение к SignalR WebSocket
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${WS_URL}/orderhub`)
      .withAutomaticReconnect()
      .build()

    connection.start()
      .then(() => {
        console.log('WebSocket connected')
      })
      .catch(err => {
        console.error('WebSocket connection error:', err)
      })

    connection.on('OrderStatusChanged', (data: { 
      orderId: string; 
      status?: string;
      paymentStatus?: string;
      orderStatus?: string;
      order?: {
        id: string;
        userId: string;
        amount: number;
        description: string;
        status: string;
        createdAt: string;
        updatedAt: string;
      };
      allOrders?: Array<{
        id: string;
        userId: string;
        amount: number;
        description: string;
        status: string;
        createdAt: string;
        updatedAt: string;
      }>;
      timestamp: string;
    }) => {
      console.log('Order status changed:', data)
      console.log('Status from event:', data.status)
      console.log('PaymentStatus from event:', data.paymentStatus)
      console.log('OrderStatus from event:', data.orderStatus)
      console.log('Status from Order:', data.order?.status)
      
      // Определяем статус: используем status, paymentStatus, или статус из order
      const paymentStatus = data.status || data.paymentStatus || data.order?.status || data.orderStatus || 'UNKNOWN'
      console.log('Final payment status:', paymentStatus)
      
      const statusMessages: { [key: string]: string } = {
        'SUCCESS': 'Заказ успешно оплачен!',
        'FAILED': 'Оплата заказа не удалась - недостаточно средств на счете',
        'FINISHED': 'Заказ успешно оплачен!',
        'CANCELLED': 'Оплата заказа не удалась - недостаточно средств на счете',
        'NEW': 'Заказ создан'
      }

      // Определяем сообщение на основе статуса
      let message = statusMessages[paymentStatus] 
      if (!message && data.order?.status) {
        message = statusMessages[data.order.status] || `Статус заказа изменен: ${data.order.status}`
      }
      if (!message) {
        message = `Статус заказа изменен: ${paymentStatus}`
      }
      
      // Определяем тип уведомления на основе статуса
      if (paymentStatus === 'SUCCESS' || data.order?.status === 'FINISHED') {
        toast.success(message, {
          position: "top-right",
          autoClose: 5000,
        })
      } else if (paymentStatus === 'FAILED' || data.order?.status === 'CANCELLED') {
        toast.error(message, {
          position: "top-right",
          autoClose: 5000,
        })
      } else {
        toast.info(message, {
          position: "top-right",
          autoClose: 5000,
        })
      }

      // Обновляем список заказов из WebSocket данных
      if (data.allOrders && data.allOrders.length > 0) {
        const ordersList: Order[] = data.allOrders.map(o => ({
          id: o.id,
          userId: o.userId,
          amount: o.amount,
          description: o.description,
          status: o.status,
          createdAt: o.createdAt,
          updatedAt: o.updatedAt
        }))
        setOrders(ordersList)
        console.log('Orders updated from WebSocket:', ordersList)
      } else if (userId) {
        // Если список заказов не пришел, загружаем через HTTP
        loadOrders()
      }

      // Обновляем баланс после изменения статуса заказа
      if (userId) {
        loadBalance()
      }
    })

    setSocket(connection)

    return () => {
      connection.stop()
    }
  }, [userId])

  const createAccount = async () => {
    if (!userId) {
      toast.error('Введите User ID')
      return
    }

    try {
      const response = await axios.post(`${API_BASE_URL}/payments/accounts`, {
        userId: userId
      })
      setAccount(response.data)
      toast.success('Счет создан успешно!')
    } catch (error: any) {
      toast.error(error.response?.data?.error || 'Ошибка при создании счета')
    }
  }

  const loadBalance = async () => {
    if (!userId) {
      toast.error('Введите User ID')
      return
    }

    try {
      const response = await axios.get(`${API_BASE_URL}/payments/accounts/${userId}/balance`)
      setAccount(response.data)
    } catch (error: any) {
      if (error.response?.status === 404) {
        setAccount(null)
        toast.info('Счет не найден. Создайте счет.')
      } else {
        toast.error('Ошибка при загрузке баланса')
      }
    }
  }

  const topUpAccount = async () => {
    if (!userId) {
      toast.error('Введите User ID')
      return
    }

    const amount = parseFloat(topUpAmount)
    if (isNaN(amount) || amount <= 0) {
      toast.error('Введите корректную сумму')
      return
    }

    try {
      const response = await axios.post(`${API_BASE_URL}/payments/accounts/${userId}/topup`, {
        amount: amount
      })
      setAccount(response.data)
      setTopUpAmount('')
      toast.success(`Счет пополнен на ${amount} руб. Новый баланс: ${response.data.balance.toFixed(2)} руб.`)
    } catch (error: any) {
      const errorMessage = error.response?.data?.error || error.response?.data || 'Ошибка при пополнении счета'
      toast.error(typeof errorMessage === 'string' ? errorMessage : JSON.stringify(errorMessage))
    }
  }

  const createOrder = async () => {
    if (!userId) {
      toast.error('Введите User ID')
      return
    }

    const amount = parseFloat(orderAmount)
    if (isNaN(amount) || amount <= 0) {
      toast.error('Введите корректную сумму заказа')
      return
    }

    if (!orderDescription) {
      toast.error('Введите описание заказа')
      return
    }

    // Предупреждение, если баланс меньше суммы заказа (но не блокируем создание)
    if (account && account.balance < amount) {
      toast.warning(`Внимание: на счете недостаточно средств (${account.balance.toFixed(2)} руб.). Заказ будет создан, но оплата может не пройти.`, {
        position: "top-right",
        autoClose: 7000,
      })
    }

    try {
      const response = await axios.post(`${API_BASE_URL}/orders`, {
        userId: userId,
        amount: amount,
        description: orderDescription
      })
      
      setOrderAmount('')
      setOrderDescription('')
      toast.success('Заказ создан! Ожидайте обработки оплаты...', {
        position: "top-right",
        autoClose: 3000,
      })
      
      // Обновляем список заказов
      setTimeout(() => {
        loadOrders()
        loadBalance() // Обновляем баланс после создания заказа
      }, 1000)
    } catch (error: any) {
      toast.error(error.response?.data?.error || 'Ошибка при создании заказа')
    }
  }

  const loadOrders = async () => {
    if (!userId) {
      return
    }

    try {
      const response = await axios.get(`${API_BASE_URL}/orders/user/${userId}`)
      setOrders(response.data)
    } catch (error: any) {
      toast.error('Ошибка при загрузке заказов')
    }
  }

  useEffect(() => {
    if (userId) {
      loadBalance()
      loadOrders()
    }
  }, [userId])

  return (
    <div className="container">
      <div className="header">
        <h1>Gozon Shop</h1>
        <p>Онлайн магазин с системой платежей и заказов</p>
      </div>
      
      <div className="grid">
        <div className="card user-input-section">
          <h2>Пользователь</h2>
          <div className="input-group">
            <label>
              User ID:
            </label>
            <input
              type="text"
              value={userId}
              onChange={(e) => setUserId(e.target.value)}
              placeholder="Введите User ID (например, 123e4567-e89b-12d3-a456-426614174000)"
            />
          </div>
          <button onClick={createAccount}>
            Создать счет
          </button>
        </div>

        {account && (
          <div className="card account-section">
            <h2>Баланс счета</h2>
            <div className="balance-display">
              <h3>Текущий баланс</h3>
              <p className="amount">{account.balance.toFixed(2)} ₽</p>
              <p className="account-id">ID: {account.id.substring(0, 8)}...</p>
            </div>
            
            <h3>Пополнить счет</h3>
            <div className="input-group">
              <label>
                Сумма пополнения:
              </label>
              <input
                type="number"
                value={topUpAmount}
                onChange={(e) => setTopUpAmount(e.target.value)}
                placeholder="Введите сумму"
                step="0.01"
              />
            </div>
            <div className="button-group">
              <button className="secondary" onClick={topUpAccount}>
                Пополнить
              </button>
              <button className="outline" onClick={loadBalance}>
                Обновить
              </button>
            </div>
          </div>
        )}

        <div className="card order-form-section">
          <h2>Создать заказ</h2>
          <div className="input-group">
            <label>
              Сумма заказа:
            </label>
            <input
              type="number"
              value={orderAmount}
              onChange={(e) => setOrderAmount(e.target.value)}
              placeholder="Введите сумму заказа"
              step="0.01"
            />
          </div>
          <div className="input-group">
            <label>
              Описание:
            </label>
            <textarea
              value={orderDescription}
              onChange={(e) => setOrderDescription(e.target.value)}
              placeholder="Введите описание заказа"
              rows={3}
            />
          </div>
          <button onClick={createOrder}>
            Создать заказ
          </button>
        </div>
      </div>

      <div className="card orders-section grid-full">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '20px' }}>
          <h2>Мои заказы</h2>
          <button className="outline" onClick={loadOrders}>
            Обновить список
          </button>
        </div>
        {orders.length === 0 ? (
          <div className="empty-state">
            <p>Заказов пока нет</p>
            <p style={{ marginTop: '8px', fontSize: '0.9rem', opacity: 0.7 }}>Создайте свой первый заказ выше</p>
          </div>
        ) : (
          <table className="orders-table">
            <thead>
              <tr>
                <th>ID заказа</th>
                <th>Сумма</th>
                <th>Описание</th>
                <th>Статус</th>
                <th>Дата создания</th>
              </tr>
            </thead>
            <tbody>
              {orders.map((order) => (
                <tr key={order.id}>
                  <td style={{ fontFamily: 'monospace', fontSize: '0.9rem' }}>{order.id.substring(0, 8)}...</td>
                  <td style={{ fontWeight: '600', color: 'var(--text-primary)' }}>{order.amount.toFixed(2)} ₽</td>
                  <td>{order.description || <span style={{ opacity: 0.5 }}>—</span>}</td>
                  <td>
                    <span className={`status-badge status-${order.status}`}>
                      {order.status === 'NEW' && 'Новый'}
                      {order.status === 'FINISHED' && 'Завершен'}
                      {order.status === 'CANCELLED' && 'Отменен'}
                    </span>
                  </td>
                  <td style={{ fontSize: '0.9rem' }}>
                    {new Date(order.createdAt).toLocaleString('ru-RU')}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      <ToastContainer />
    </div>
  )
}

export default App

