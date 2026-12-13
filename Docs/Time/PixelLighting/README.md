# Ánh sáng ngày đêm giữ nét pixel art

## Nguyên nhân màn hình bị bạc màu

Có hai nguyên nhân trong dự án:

1. Nền `Image` trắng alpha 0,392 trên controller `Canvas/TradingUI` cũ vẫn hiện
   khi cửa sổ giao dịch thật đã đóng. Nó phủ trắng gameplay ngay cả giữa trưa và
   còn có `raycastTarget` bật. Nền thừa đã được tắt trong scene Vung1, trong
   `TradingUI.Awake` và trong công cụ cấu hình giao dịch để không tái xuất hiện.
2. Hiệu ứng đêm cũ pha một màu xanh với alpha lên toàn bộ cảnh, làm vùng đen
   thành xanh và giảm tương phản. Hiệu ứng mới nhân RGB ánh sáng với framebuffer:
   vùng đen vẫn đen, chi tiết và cạnh pixel không bị trộn với màu phủ.

## Hình thức mới

- 08:00–15:00: hệ số RGB bằng trắng; màu gameplay giữ nguyên.
- Bình minh: hơi lạnh, chuyển nhẹ sang sáng ấm rồi về màu gốc.
- Chiều: giảm xanh dương để tạo sắc ấm, tránh lớp cam pha trắng.
- Hoàng hôn: chuyển dần qua tím, sang đêm lạnh, tối vừa đủ đọc cảnh vật.
- Đêm: có ánh sáng ấm ở hai cửa sổ thật của nhà chính. Ánh sáng gắn với transform
  ngôi nhà, bị dọn cùng scene, không theo camera hay người chơi.
- Các chuyển tiếp đều nội suy liên tục, kể cả 23:59 → 00:00.
- HUD vẽ sau ánh sáng. Lịch, túi đồ, tiền và giao dịch không nhận màu đêm.
- Không dùng bloom, blur, texture ảnh phủ hay giảm độ phân giải cảnh. Shader
  không đọc/lấy mẫu lại ảnh gameplay; cạnh vùng sáng được căn theo lưới 16 PPU.

Hướng thẩm mỹ tham khảo [hình ảnh chính thức của Stardew Valley](https://www.stardewvalley.net/media/):
giữ nét pixel, phân biệt chiều ấm/đêm lạnh, tạo điểm sáng ấm cục bộ. Đây là cách
thể hiện phù hợp với asset và Built-in Render Pipeline của dự án, không phải bản
sao mã hay thiết lập render nội bộ của Stardew Valley.

## Cấu hình

- Prefab `Assets/Resources/FarmTimeSystem.prefab`, component `FarmTimePresentation`:
  `Lighting Strength` điều chỉnh cường độ (0 = tắt); `Warm Window Lights` bật/tắt
  ánh sáng cửa sổ.
- `FarmDayNightPalette.cs`: các mốc giờ và hệ số màu. Giá trị là hệ số ánh sáng,
  không phải màu sơn phủ có alpha.
- Component `FarmNightLight`: có thể gắn lên đèn/cửa sổ khác, chỉnh `Radius`,
  `Strength`, `Color`. Tối đa 8 nguồn sáng trong khung nhìn.
- Material `Assets/Resources/DayNightMultiply.mat` tham chiếu trực tiếp shader,
  nên được đưa vào build cùng prefab, không phụ thuộc `Shader.Find` lúc chạy.

## Kiểm thử và hình ảnh

`DayNightLightingTests` kiểm tra bảng màu, chuyển tiếp, phép nhân màu trên GPU,
vùng đen, cạnh pixel, ánh sáng cửa sổ, HUD, nền giao dịch thừa và đổi scene.
Các ca `AmbientWildlifeTests` cũng được chạy lại để kiểm tra hồi quy.

- [06:00](06-after.png), [12:00](12-after.png), [17:00](17-after.png),
  [19:00](19-after.png), [22:00](22-after.png).
- [Trước khi sửa lúc 22:00](22-before.png): tái hiện cả màu phủ cũ và nền giao
  dịch thừa trên cùng góc camera với ảnh sau khi sửa.
- `playmode-results.xml`: kết quả NUnit; `validation-summary.txt`: tóm tắt.

Các ảnh được render bằng Unity 6000.3.24f1 có đồ họa, bao gồm Canvas thật. Do
batchmode không có Game View, công cụ kiểm thử render cảnh và các Canvas vào
RenderTexture chỉ để chụp ảnh. Gameplay thực tế dùng Canvas overlay trực tiếp.
