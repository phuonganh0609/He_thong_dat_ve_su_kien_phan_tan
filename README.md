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

## Thử tạo và tra cứu yêu cầu đặt vé

Khi PostgreSQL và API đang chạy, mở PowerShell và dùng mã sự kiện, mã người dùng từ dữ liệu mẫu:

```powershell
$api = "http://localhost:5080"
$userId = "00000000-0000-0000-0000-000000000101"
$body = @{
    eventId = "00000000-0000-0000-0000-000000000001"
    userId = $userId
    quantity = 2
} | ConvertTo-Json

$response = Invoke-WebRequest "$api/bookings" -Method Post -ContentType "application/json" -Body $body
$response.StatusCode
$booking = $response.Content | ConvertFrom-Json
$booking
Invoke-RestMethod "$api/bookings/$($booking.id)"
Invoke-RestMethod "$api/users/$userId/bookings"
```

`POST /bookings` trả `202 Accepted` cùng header `Location` trỏ tới yêu cầu mới. API lưu yêu cầu `Pending` trước khi trả lời. Tiến trình nền gửi mã đặt vé qua RabbitMQ và chỉ ghi `dispatched_at` sau khi broker xác nhận. Nếu broker tạm dừng, yêu cầu vẫn có thể tra cứu và sẽ được gửi lại khi broker phục hồi.

Thử đổi `quantity` thành `0` để kiểm tra phản hồi `400`. Mã sự kiện, người dùng hoặc yêu cầu đặt vé đúng định dạng nhưng không tồn tại trả `404`. Người dùng tồn tại chưa có yêu cầu nhận `200` với danh sách rỗng.

## Chạy RabbitMQ và Booking Worker

Nếu đang dùng cơ sở dữ liệu tạo từ Tuần 3, chạy `database/003-booking-dispatch.sql` trên cơ sở dữ liệu đó trước khi khởi động API mới. Container PostgreSQL mới ở hướng dẫn trên tự chạy cả ba script.

```powershell
docker run --name ticketing-rabbitmq --rm -d -p 127.0.0.1:5672:5672 -e RABBITMQ_DEFAULT_USER=ticketing -e RABBITMQ_DEFAULT_PASS=ticketing_dev rabbitmq:4
```

Đặt `RabbitMQ__Uri` trong terminal API trước khi chạy hoặc khởi động lại API. Trong terminal riêng, đặt cả hai biến dưới đây rồi chạy Worker:

```powershell
$env:RabbitMQ__Uri = "amqp://ticketing:ticketing_dev@127.0.0.1:5672"
$env:ConnectionStrings__TicketDatabase = "Host=127.0.0.1;Port=55432;Database=ticketing;Username=ticketing;Password=ticketing_dev"
dotnet run --project src/Ticket.Worker
```

Thử gửi một yêu cầu khi Worker chưa chạy, sau đó chạy Worker. Đối chiếu mã đặt vé giữa phản hồi HTTP, log `Published booking` của API và log `Received booking` của Worker. Worker xác nhận đã đọc yêu cầu từ PostgreSQL bằng ACK. Yêu cầu giữ trạng thái `Pending` và số vé giữ nguyên trong bản Tuần 4. RabbitMQ có thể giao lại thông điệp nếu tiến trình gặp lỗi, nên bước xác nhận vé ở Tuần 5 cần xử lý an toàn khi nhận lại cùng mã.

Chạy `dotnet run --project src/Ticket.Client` để gọi `GET /` và kiểm tra tiến trình API.

Các yêu cầu đã được Worker Tuần 4 đọc và ACK sẽ vẫn là `Pending` nhưng đã rời hàng đợi. Nếu tiếp tục dùng dữ liệu này ở Tuần 5, cần đưa các yêu cầu đó vào hàng đợi lại để Worker mới xác nhận vé.
Client mặc định gọi `http://localhost:5080`. Đặt biến môi trường `TICKET_API_URL` nếu chạy API ở địa chỉ khác.
