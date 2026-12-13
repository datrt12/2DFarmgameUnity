# Unity Farming Game — Gemini CLI Handoff Pack

## Mục đích
Bộ tài liệu này giúp Gemini CLI tiếp quản dự án Unity Farming Game mà không tự ý viết lại hoặc làm hỏng các hệ thống hiện có.

## Cách sử dụng
1. Sao lưu toàn bộ project Unity trước khi cho AI thao tác.
2. Giải nén/copy các file Markdown trong bộ này vào thư mục gốc:
   `D:\Game Nong Trai\FarmGame`
3. Mở terminal tại thư mục project và chạy `gemini`.
4. Đọc `GEMINI.md` trước khi yêu cầu Gemini làm việc.
5. Yêu cầu Gemini chỉ audit project trước. Chưa cho phép sửa code.
6. Kiểm tra báo cáo và đối chiếu trực tiếp trong Unity Editor.
7. Sau khi xác nhận báo cáo, mới cho Gemini cập nhật tài liệu dự án và bắt đầu task nhỏ đầu tiên.

## Giới hạn quan trọng của bộ bàn giao
Tài liệu này tổng hợp thông tin đã được trao đổi trong các cuộc trò chuyện trước. Nó KHÔNG phải bản quét trực tiếp repository hiện tại. Vì vậy:
- Các thông tin lịch sử được đánh dấu là `đã từng được báo cáo` hoặc `theo kế hoạch`.
- Không khẳng định một tính năng vẫn hoạt động ở phiên bản project hiện tại nếu chưa kiểm tra.
- Tình trạng scene, script, prefab, Inspector reference, save data, lỗi compile và Git working tree phải được Gemini xác minh từ project thật.

## Các file
- `GEMINI.md`: chỉ dẫn gốc tự động nạp cho Gemini CLI.
- `PROJECT_CONTEXT.md`: mục tiêu, công nghệ, asset, quy ước và bối cảnh.
- `PROJECT_ARCHITECTURE.md`: kiến trúc dự kiến/đã từng mô tả và checklist xác minh.
- `DEVELOPMENT_STATUS.md`: tiến độ, hạng mục đã làm, đang làm, chưa xác minh.
- `DEVELOPMENT_HISTORY.md`: mốc phát triển và các quyết định từng được trao đổi.
- `AI_CODING_RULES.md`: quy tắc an toàn khi AI đọc/sửa code.
- `FIRST_AUDIT_PROMPT.md`: prompt đầu tiên để Gemini audit chỉ đọc.

## Trạng thái thông tin
Ngày lập bộ bàn giao: 2026-12-01.
Thông tin được tổng hợp từ ngữ cảnh trò chuyện hiện có; có thể thiếu các quyết định hoặc thay đổi chưa được lưu trong ngữ cảnh. Nếu code thực tế mâu thuẫn với tài liệu, ưu tiên code và cấu hình hiện tại sau khi kiểm tra, đồng thời ghi nhận sự khác biệt.
