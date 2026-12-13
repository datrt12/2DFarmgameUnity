# Thời gian và ngày đêm

Hệ thống tự khởi tạo từ `Assets/Resources/FarmTimeSystem.prefab` khi vào Play Mode hoặc chạy bản build. Không cần gắn thêm component vào scene. Bắt đầu ngày 1 lúc 06:00; đồng hồ, số ngày và HUD giữ nguyên khi chuyển khu vực.

| Khoảng giờ game | Thời lượng thực | Tốc độ cây |
| --- | --- | --- |
| 06:00–18:00 | 20 phút | 100% |
| 18:00–06:00 | 10 phút | 120% |
| Một vòng 24 giờ | 30 phút | 1.920 giây tăng trưởng |

Để đáp ứng tỷ lệ 20/10 phút, một giờ ban ngày kéo dài 100 giây thực, một giờ ban đêm kéo dài 50 giây thực. HUD dùng `HH:mm` từ 00:00 đến 23:59, tăng số ngày tại 00:00. Cả thời gian và cây tạm dừng khi `Time.timeScale = 0`.

Hiệu ứng ngày đêm đã được đổi sang nhân màu RGB để giữ nét và tương phản pixel art; ban ngày giữ màu gốc, chiều ấm, đêm lạnh, có ánh sáng cửa sổ cục bộ. Nền trắng thừa của TradingUI cũng đã được tắt. Xem [hướng dẫn và ảnh trước–sau](PixelLighting/README.md). Canvas ánh sáng ở order -100, HUD vẽ sau nên giữ màu riêng. Icon đồng hồ vẫn dùng các ảnh gốc trong Assets/clock.

`CropPlant` tích lũy thời gian tăng trưởng từ đồng hồ. Ban đêm hệ số là 1,2, áp dụng cả các giai đoạn và thời gian chờ chín cuối cùng. Ví dụ giai đoạn 10 giây ban ngày cần khoảng 8,333 giây ban đêm. Frame đi qua ranh giới ngày/đêm được chia đúng tỷ lệ; phần thời gian dư được giữ cho giai đoạn tiếp theo.

## Chỉnh sửa

- Prefab `FarmTimeSystem`: sửa `Starting Hour`, vị trí, kích thước và màu HUD trong Prefab Mode.
- `FarmTimePresentation.cs`: các mốc giờ và bảng màu cảnh.
- `FarmGameTime.cs`: các mốc chu kỳ và tích lũy thời gian.
- Menu **FarmGame > Time > Build Time System** tái tạo prefab với bố cục mặc định, dùng theme túi đồ hiện có.

## Kiểm tra

Trong Play Mode, chạy **FarmGame > Time > Run Play Mode Checks**. Kết quả ở [validation.txt](validation.txt): 17 kiểm tra cho thời lượng ngày/đêm, đổi ngày, nhiều chu kỳ, frame qua ranh giới, định dạng giờ, hệ số cây thật và kết nối HUD.

Ảnh minh họa chạy thực tế trong Unity: [sáng](morning.png), [trưa](noon.png), [chiều](afternoon.png), [tối](evening.png), [đêm](night.png).
