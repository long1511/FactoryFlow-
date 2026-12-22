# Hướng dẫn FactoryFlow (tiếng Việt)

Dự án cá nhân để học ASP.NET Core 8 và Next.js. Khi phỏng vấn hãy nói thật: bạn có nền C# (WinForms, ADO.NET,
SQL Server) và 4 năm làm web; dự án này để chuyển sang ASP.NET Core, chưa phải kinh nghiệm đi làm.

## 1. Chạy thử

```bash
docker compose up --build        # mở http://localhost:3000
```

Không có Docker: `cd backend && dotnet run --project src/FactoryFlow.Api` (SQLite) và `cd frontend && npm run dev`.
Tài khoản: `planner@factoryflow.test`, `operator@factoryflow.test`, `admin@factoryflow.test`, mật khẩu `password123`.

Thử luồng: đăng nhập planner → Lệnh sản xuất → tạo lệnh "Ghế xếp" 100 cái → Cấp vật tư (thấy thiếu khung thép)
→ tạo lệnh 20 cái → cấp vật tư → đăng nhập operator → Bắt đầu → Báo hoàn thành → xem Tổng quan và thẻ kho.

## 2. Đọc code theo thứ tự

1. `Domain/Entities.cs`: bảng, vai trò, máy trạng thái lệnh sản xuất (`Transitions`).
2. `Data/AppDbContext.cs`: index, check constraint, `Version` là concurrency token.
3. `Features/ProductionOrderService.cs`: cấp vật tư "tất cả hoặc không", trả vật tư khi huỷ, ghi sổ kho.
4. `Features/Retry.cs`: khi 2 người cùng sửa một vật tư, người sau bị từ chối, hệ thống đọc lại và thử lại.
5. `Features/DashboardService.cs` + `DashboardCache.cs`: GROUP BY trong DB, cache Redis, xoá cache khi dữ liệu đổi.
6. `Common/Errors.cs`: lỗi nghiệp vụ → ProblemDetails (chuẩn RFC 7807).
7. `frontend/src/lib/workflow.ts`: UI chỉ hiện nút hợp lệ theo vai trò và trạng thái; API vẫn kiểm tra lại.

## 3. Câu hỏi phỏng vấn

**Optimistic vs pessimistic locking?**
Pessimistic: khoá dòng (`SELECT ... FOR UPDATE`) trước khi sửa, người khác phải chờ. Optimistic: không khoá, khi ghi
kiểm tra `Version` còn như lúc đọc không; nếu đã đổi thì báo xung đột và thử lại. Ở đây dùng optimistic vì xung đột
hiếm, không giữ khoá lâu; dự án Python (ShopAgent) dùng pessimistic để so sánh.

**Vì sao sổ kho (StockMovements) chỉ thêm, không sửa?**
Để giải thích được tồn kho hiện tại: tổng các dòng = tồn. Kiểm kê cũng là một dòng `Adjustment` có lý do.

**Cache invalidation làm thế nào?**
Dashboard lưu trong `IDistributedCache` (Redis). Mọi thay đổi kho hoặc lệnh gọi `InvalidateAsync`, nên không bao giờ
hiện số cũ; hết hạn sau 5 phút để phòng sót.

**Phân quyền?**
JWT chứa role; `[Authorize(Roles = "Admin,Planner")]` ở controller. Frontend ẩn nút theo vai trò nhưng không phải lớp
bảo vệ, API mới là nơi kiểm tra.

**Migration?**
EF Core migration cho PostgreSQL. CI áp migration vào DB trống rồi so schema với schema EF sinh từ model, lệch là fail.

**So với C# WinForms + ADO.NET đã làm?**
ADO.NET viết SQL tay, gọi stored procedure; EF Core là ORM, LINQ sinh SQL. Vẫn dùng chung kiến thức SQL Server:
transaction, index, khoá. ASP.NET Core thêm DI có sẵn, middleware, model validation, ProblemDetails.

## 4. Nên tự làm thêm

1. Thêm SQL Server (provider `UseSqlServer`) để khớp JD có MSSQL. *Dễ.*
2. Trang quản trị bằng Angular cho cùng API. *Trung bình.*
3. Gửi sự kiện "lệnh hoàn thành" qua Kafka/RabbitMQ cho hệ thống khác. *Khó.*
