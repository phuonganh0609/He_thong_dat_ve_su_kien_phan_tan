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

## Chạy API sự kiện với PostgreSQL

Yêu cầu .NET SDK 10 và Docker Engine. Từ thư mục gốc, chạy PostgreSQL 17 với dữ liệu mẫu. Mật khẩu dưới đây chỉ dùng cho môi trường phát triển cục bộ.

```powershell
$dbScripts = (Resolve-Path .\database).Path
docker run --name ticketing-postgres --rm -d -p 127.0.0.1:55432:5432 -e POSTGRES_DB=ticketing -e POSTGRES_USER=ticketing -e POSTGRES_PASSWORD=ticketing_dev --mount "type=bind,source=$dbScripts,target=/docker-entrypoint-initdb.d,readonly" postgres:17
docker logs ticketing-postgres
```

Sau khi log báo hoàn tất khởi tạo và PostgreSQL sẵn sàng nhận kết nối, chạy API trong PowerShell:

```powershell
$env:ConnectionStrings__TicketDatabase = "Host=127.0.0.1;Port=55432;Database=ticketing;Username=ticketing;Password=ticketing_dev"
dotnet build
dotnet run --project src/Ticket.Api
```

Mở terminal khác để thử ba ca theo bài thực hành 2.2:

```powershell
curl.exe -i http://localhost:5080/events
curl.exe -i http://localhost:5080/events/00000000-0000-0000-0000-000000000001
curl.exe -i http://localhost:5080/events/00000000-0000-0000-0000-000000000999
```

Kết quả dự kiến lần lượt là `200 OK` với danh sách sự kiện, `200 OK` với sự kiện mẫu còn 120 vé và `404 Not Found` với mã lỗi `EVENT_NOT_FOUND`.

Worker và Client đang ở bước khởi tạo. Có thể chạy từng project trong terminal riêng để kiểm tra khởi động:

```powershell
dotnet run --project src/Ticket.Worker
dotnet run --project src/Ticket.Client
```

Client gọi endpoint `GET /` để kiểm tra tiến trình API.
Client mặc định gọi `http://localhost:5080`. Đặt biến môi trường `TICKET_API_URL` nếu chạy API ở địa chỉ khác.
