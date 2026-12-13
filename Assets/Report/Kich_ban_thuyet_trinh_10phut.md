# Kịch Bản Thuyết Trình 10 Phút (23 Slide — Đầy Đủ Ảnh Kết Quả & Kết Luận)

- **Đề tài:** Thiết kế và phát triển game xây dựng nông trại
- **Sinh viên:** Bùi Thế Mạnh Đạt — MSV: 671270 (Khóa 67, Bộ môn Mạng và Hệ thống thông tin, Khoa Công nghệ Thông tin, Học viện Nông nghiệp Việt Nam)
- **Giảng viên hướng dẫn:** ThS. Nguyễn Thị Lan
- **File slide tương ứng:** `bao-cao-khoa-luan-farmgame.pptx` (toàn bộ lời thoại đã được nhúng sẵn vào mục Notes từng slide).

---

## Slide 1: Thiết kế và phát triển game xây dựng nông trại
- **Thời lượng:** `0:00 - 0:20 (20 giây)`

> Em xin chào Quý thầy cô. Em là Bùi Thế Mạnh Đạt, mã sinh viên 671270, Khóa 67, Bộ môn Mạng và Hệ thống thông tin, Khoa Công nghệ Thông tin, Học viện Nông nghiệp Việt Nam. Hôm nay em xin trình bày trong 10 phút khóa luận tốt nghiệp “Thiết kế và phát triển game xây dựng nông trại”, do Thạc sĩ Nguyễn Thị Lan hướng dẫn.

## Slide 2: Nội dung trình bày
- **Thời lượng:** `0:20 - 0:35 (15 giây)`

> Bài trình bày gồm 4 phần: đặt vấn đề và mục tiêu, công nghệ sử dụng và kiến trúc hệ thống, kết quả triển khai sản phẩm thực tế, và cuối cùng là kiểm thử, kết luận cùng hướng phát triển.

## Slide 3: Lý do chọn đề tài
- **Thời lượng:** `0:35 - 1:10 (35 giây)`

> Lý do chọn đề tài gồm ba điểm: dòng game nông trại 2D đang được ưa chuộng nhờ nhịp chơi thư giãn; phù hợp định hướng số hóa quy trình canh tác và chăn nuôi tại Học viện Nông nghiệp Việt Nam; và phần lớn đồ án game 2D của sinh viên hiện mới dừng ở bản mẫu ngắn, ít đề tài giải quyết trọn vẹn một mô phỏng đa hệ thống.

## Slide 4: Công nghệ và công cụ sử dụng
- **Thời lượng:** `1:10 - 1:55 (45 giây)`

> Về công nghệ sử dụng, dự án xây dựng trên Unity 6.3 và ngôn ngữ C#. Bản đồ dùng 2D Tilemap, giao diện thiết kế bằng uGUI, TextMesh Pro và Aseprite. Điều khiển dùng Input System, camera bằng Cinemachine, 25 bộ hoạt ảnh 4 hướng dùng Animation 2D và ánh sáng ngày đêm xử lý bằng Shader 2D. Dữ liệu cấu hình tách qua hơn 300 tệp ScriptableObject, lưu tiến trình bằng JSON kèm mã SHA-256 và 68 tệp âm thanh điều phối qua AudioMixer.

## Slide 5: Kiến trúc ba tầng của hệ thống
- **Thời lượng:** `1:55 - 2:40 (45 giây)`

> Với hơn 200 kịch bản C# cốt lõi, em tổ chức hệ thống theo kiến trúc ba tầng như Hình 3.4: tầng giao diện ở trên, tầng nghiệp vụ gameplay ở giữa gồm cả lò nung và lò nấu ăn, và tầng dữ liệu ở dưới. Các tầng giao tiếp lỏng bằng C# Events nên giao diện tự cập nhật khi dữ liệu đổi. Tầng dữ liệu tách thành hai phần: cấu hình tĩnh bằng ScriptableObject và tiến trình người chơi lưu đa khe JSON.

## Slide 6: Các cơ chế kỹ thuật chính
- **Thời lượng:** `2:40 - 3:30 (50 giây)`

> Về kỹ thuật, em tập trung giải quyết bốn cơ chế chính. Canh tác lưới 2D dùng WorldToCell và Linecast, ghép gạch tự động 3x3 ô, hỗ trợ công cụ 5 bậc diện rộng tới 6x3 ô và cây lớn theo phút game độc lập FPS. Giao dịch cửa hàng chụp bản sao tạm túi đồ và tiền, gặp lỗi tự hoàn tác nguyên vẹn. Quái hầm ngục điều khiển bằng máy trạng thái FSM 7 bước kết hợp sổ ghi chống tính trùng sát thương. Và dữ liệu JSON bọc mã SHA-256, ghi tệp tạm .tmp kèm bản dự phòng .bak.

## Slide 7: Vòng lặp lối chơi khép kín
- **Thời lượng:** `3:30 - 4:05 (35 giây)`

> Các phân hệ liên kết thành vòng lặp khép kín bốn chặng: trồng trọt, chăn nuôi và câu cá lấy nguyên liệu nấu 16 món ăn; món ăn vừa bán cho NPC Sigma kiếm vàng vừa mang vào hầm ngục bấm phím R hồi máu và thể lực. Dưới mỏ đào quặng và than đá mang về lò nung luyện phôi, nâng cấp công cụ tại lò rèn để quay lại sản xuất hiệu quả hơn và tăng 4 nhánh kỹ năng.

## Slide 8: Màn hình chính và tạo nhân vật
- **Thời lượng:** `4:05 - 4:25 (20 giây)`

> Sang phần kết quả triển khai thực tế từ báo cáo. Hình 3.20 là màn hình chính có 4 nút điều hướng và nút đổi ngôn ngữ Việt, Anh tức thời. Hình 3.21 là giao diện tạo nhân vật cho phép đặt tên và tùy biến 9 lớp ngoại hình pixel 4 hướng.

## Slide 9: Cài đặt và hướng dẫn tân thủ
- **Thời lượng:** `4:25 - 4:40 (15 giây)`

> Hình 3.22 là bảng cài đặt tùy chỉnh âm thanh 5 kênh, màn hình, ngôn ngữ và phím tắt. Khi bắt đầu chơi mới, người chơi vào màn hướng dẫn tân thủ ở Hình 4.1 gồm 8 bước thực hành trực tiếp kèm mũi tên chỉ đường và nút Bỏ qua.

## Slide 10: Khu vực nông trại và cụm HUD
- **Thời lượng:** `4:40 - 4:55 (15 giây)`

> Hình 4.2 và 4.3 minh họa không gian nông trại với cụm HUD gọn sát bốn cạnh: đồng hồ ngày đêm, thời tiết, mùa, số vàng, bản đồ thu nhỏ, thanh thể lực, thanh chọn nhanh 7 ô và sổ tay hướng dẫn mở bằng phím G.

## Slide 11: Nhà nông trại và canh tác đất
- **Thời lượng:** `4:55 - 5:15 (20 giây)`

> Bên trong nhà nông trại ở Hình 4.4 có giường ngủ chuyển ngày đồng bộ, hai rương đồ 20 ô và bếp nấu ăn. Ngoài ruộng ở Hình 4.5 phân biệt rõ đất chưa cuốc, đất khô, đất tưới ướt tự ghép viền và 15 giống cây trồng theo mùa cùng nhà kính quanh năm.

## Slide 12: Túi đồ 20 ô và thẻ kỹ năng
- **Thời lượng:** `5:15 - 5:35 (20 giây)`

> Trong cửa sổ Menu 8 thẻ, Hình 4.6 hiển thị túi đồ 20 ô đồng bộ với thanh chọn nhanh và thùng rác hoàn tiền. Hình 4.7 là thẻ kỹ năng theo dõi tiến độ 4 nhánh nông nghiệp, khai mỏ, câu cá và chiến đấu có chọn chuyên ngành ở cấp 5 và cấp 10.

## Slide 13: Bảng lịch dương và chu kỳ 4 mùa
- **Thời lượng:** `5:35 - 5:50 (15 giây)`

> Hình 4.8 là bảng lịch dương lưới 6x7 ngày theo lịch thực tế có hỗ trợ năm nhuận, chia 4 mùa Xuân, Hè, Thu, Đông. Lịch liên kết trực tiếp với hệ thống ánh sáng ngày đêm, thời tiết mưa tự tưới và chu trình sinh trưởng cây trồng.

## Slide 14: Cửa hàng NPC Sigma và lò rèn
- **Thời lượng:** `5:50 - 6:10 (20 giây)`

> Tại khu giao thương, Hình 4.9 là cửa hàng NPC Sigma với 4 thẻ mua bán hàng hóa, vật nuôi và tự lọc hạt giống theo mùa hiện tại. Hình 4.10 là giao diện lò rèn nâng cấp 7 dòng công cụ qua 5 bậc mất 2 ngày, tự khóa nút khi thiếu nguyên liệu.

## Slide 15: Bãi chăn nuôi và câu cá nhịp điệu
- **Thời lượng:** `6:10 - 6:30 (20 giây)`

> Hình 4.11 là bãi chăn nuôi với 6 vật nuôi khởi tạo trong tổng số 9 loài đã cấu hình, có máng cỏ tự động, bong bóng báo thu sữa, lông và mũi tên chỉ trứng rơi. Hình 4.12 là trò chơi nhỏ câu cá bấm 4 phím D, F, J, K đồng bộ âm thanh phần cứng với 24 loài cá và 26 bản nhạc.

## Slide 16: Hầm ngục 100 tầng và quản lý khe lưu
- **Thời lượng:** `6:30 - 6:50 (20 giây)`

> Hình 4.13 minh họa chiến đấu cận chiến với Cave Slime tại hầm ngục tầng 1; thanh máu tự bật cạnh thể lực và bản đồ đổi sang sơ đồ hang trong 100 tầng 4 độ khó, có thang máy mỗi 5 tầng và rương mốc 25, 50, 75, 100. Hình 4.14 là giao diện quản lý không giới hạn khe lưu JSON kèm kiểm tra toàn vẹn SHA-256.

## Slide 17: Lò nung quặng và lò nấu ăn
- **Thời lượng:** `6:50 - 7:10 (20 giây)`

> Để khép kín chuỗi sản xuất, Hình 4.15 là lò nung quặng với 7 công thức luyện phôi kim loại tính theo phút game. Hình 4.16 là lò nấu ăn và bếp nhà gồm 4 nhóm công thức với 16 món ăn dùng hồi máu, thể lực hoặc bán lấy vàng.

## Slide 18: Tài nguyên chế biến và công cụ F1
- **Thời lượng:** `7:10 - 7:25 (15 giây)`

> Hình 4.17 tổng hợp bộ đồ họa Pixel Art của lò nung, lò nấu và 16 món ăn. Hình 4.18 là bảng công cụ kiểm thử nhanh phím F1 gồm 6 thẻ ngang hàng, giúp tua nhanh lò nung, làm chín cây, cấp đồ mẫu và dịch chuyển mỏ để kiểm thử và demo nhanh.

## Slide 19: Kết quả kiểm thử 19 kịch bản
- **Thời lượng:** `7:25 - 8:05 (40 giây)`

> Về kiểm thử, em chạy 19 kịch bản trọng tâm trên Unity 6.3, ghi nhận 0 lỗi biên dịch và 0 ngoại lệ runtime. Có 13 trên 19 kịch bản đạt trực tiếp — trong đó 1 mục di chuyển nhân vật có lưu ý kỹ thuật nhỏ về đặt vận tốc trong FixedUpdate, test tự động lò nung đạt 28 trên 28 và lò nấu đạt 100 phần trăm. Ngoài ra có 2 kịch bản chu kỳ dài kiểm tra qua mã nguồn, 3 kịch bản còn lỗi nhỏ ở nhãn kỹ năng câu cá và thị trấn, và 1 mục phụ trợ ở dạng khung mẫu.

## Slide 20: Tổng hợp kết quả đạt được
- **Thời lượng:** `8:05 - 8:40 (35 giây)`

> Tổng hợp lại các kết quả đạt được theo Mục 5.1 báo cáo: về công nghệ và mã nguồn, dự án xây dựng trên Unity 6.3 và C# theo kiến trúc ba tầng gồm hơn 200 kịch bản cốt lõi và hơn 300 tệp cấu hình ScriptableObject. Về gameplay, hệ thống kết nối 5 cảnh chơi với 15 giống cây 4 mùa, 9 loài vật nuôi, 24 loài cá, 7 công thức nung quặng, 16 món ăn và hầm ngục 100 tầng. Toàn bộ giao diện khung gỗ hỗ trợ song ngữ Việt, Anh, tích hợp 68 tệp âm thanh, lưu đa khe JSON kèm SHA-256 và vận hành không phát sinh lỗi runtime.

## Slide 21: Hạn chế và hướng phát triển
- **Thời lượng:** `8:40 - 9:15 (35 giây)`

> Về hạn chế, cảnh thị trấn đã có 100 phòng nhưng chưa có NPC cư dân, hai thẻ Social và Crafting mới là khung mẫu, còn điểm kỹ thuật cần chuyển vận tốc sang FixedUpdate và chưa đo FPS, RAM trên bản build .exe. Hướng phát triển tiếp theo là hoàn thiện cư dân thị trấn, bổ sung chế tạo máy chế biến và hệ thống tưới tự động, thêm vũ khí tầm xa, Boss hầm ngục và đo Profiler để đóng gói hoàn chỉnh trên Windows.

## Slide 22: Kết luận
- **Thời lượng:** `9:15 - 9:45 (30 giây)`

> Kết luận lại, đề tài đã hoàn thành mục tiêu thiết kế và phát triển trò chơi mô phỏng nông trại 2D trên nền tảng Unity 6.3 và C#. Việc áp dụng kiến trúc ba tầng kết hợp ScriptableObject và lưu trữ JSON kèm mã kiểm tra SHA-256 giúp hệ thống gọn gàng, dễ mở rộng và an toàn dữ liệu. Các phân hệ từ canh tác, chăn nuôi, câu cá, chế biến đến hầm ngục 100 tầng đều vận hành liên kết ổn định, tạo nền tảng sẵn sàng cho việc mở rộng nội dung và đóng gói sản phẩm hoàn chỉnh.

## Slide 23: Cảm ơn Quý thầy cô đã lắng nghe
- **Thời lượng:** `9:45 - 10:00 (15 giây)`

> Em xin trân trọng cảm ơn Quý thầy cô đã lắng nghe và rất mong nhận được ý kiến góp ý, câu hỏi cũng như xin phép demo trực tiếp sản phẩm trên máy ạ.

---
**Tổng thời lượng:** `10 phút 00 giây` (23 slide).
