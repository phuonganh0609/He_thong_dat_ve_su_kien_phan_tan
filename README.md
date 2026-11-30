# Hệ thống đặt vé sự kiện phân tán

Người dùng xem sự kiện, gửi yêu cầu đặt vé và tra cứu kết quả. Ticket API tiếp nhận yêu cầu qua HTTP. Booking Worker xác nhận vé bất đồng bộ qua RabbitMQ.

```mermaid
flowchart LR
    Client["Console Client"] -->|HTTP REST| API["Ticket API"]
    API -->|AMQP| MQ["RabbitMQ"]
    MQ -->|AMQP| Worker["Booking Worker"]
    API --> DB[("PostgreSQL")]
    Worker --> DB
```

## Luồng đặt vé dự kiến

1. Client gửi mã sự kiện, mã người dùng và số lượng vé.
2. API kiểm tra đầu vào, lưu yêu cầu ở trạng thái `Pending` và chuyển công việc xác nhận qua RabbitMQ.
3. Worker kiểm tra số vé. Nếu đủ vé, Worker cập nhật trạng thái `Confirmed` và trừ số vé trong cùng giao dịch. Nếu thiếu vé, Worker lưu trạng thái `Rejected`.
4. Client dùng mã đặt vé để tra cứu trạng thái đã lưu.

## API theo đề tài

| Endpoint | Chức năng |
| --- | --- |
| `GET /events` | Liệt kê sự kiện và số vé còn lại |
| `GET /events/{id}` | Xem chi tiết sự kiện |
| `POST /bookings` | Gửi yêu cầu đặt vé |
| `GET /bookings/{id}` | Tra cứu trạng thái yêu cầu |
| `GET /users/{userId}/bookings` | Liệt kê các yêu cầu đặt vé của người dùng |

## Khung dự án Tuần 1

Ba project .NET 10 nằm trong `src/`. Các endpoint nghiệp vụ, PostgreSQL và RabbitMQ sẽ được tích hợp ở các bước tiếp theo.

```powershell
dotnet build
dotnet run --project src/Ticket.Api
dotnet run --project src/Ticket.Worker
dotnet run --project src/Ticket.Client
```

Chạy từng lệnh `dotnet run` trong terminal riêng. API có endpoint `GET /` để kiểm tra tiến trình khởi động.
Client mặc định gọi `http://localhost:5080`. Đặt biến môi trường `TICKET_API_URL` nếu chạy API ở địa chỉ khác.
