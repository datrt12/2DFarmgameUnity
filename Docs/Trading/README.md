# Hệ thống giao dịch NPC – FarmGame

Đã cấu hình và lưu trực tiếp bằng Unity MCP trong `Assets/Vung1.unity`. Mở Scene này và nhấn Play. Các thay đổi chưa commit có từ trước được giữ nguyên; không reset/clean Git, không xóa Scene/Prefab, không cài package.

## Chơi thử

1. Đến gần NPC hiện có, nhấn **E**, chờ chữ hiện xong (hoặc nhấn E để hiện hết).
2. Chọn **Giao dịch**. NPC đứng yên cho đến khi đóng cửa sổ.
3. Chọn công thức bên trái; bên phải hiển thị tổng nguyên liệu, tiền, đầu ra và tài nguyên đang có. Dùng **− / +**, rồi **TRAO ĐỔI**. Số lần trên UI giới hạn 1–999, đồng thời kiểm tra tiền, nguyên liệu, chỗ chứa và giới hạn lượt.
4. 12 ô phía dưới đọc Inventory hiện có của Player. Nhấp vật phẩm để chọn công thức nhận loại vật phẩm đó. Hover để xem tên, mô tả và số lượng đang có.
5. Kéo từ Inventory vào ô nguyên liệu đúng loại để chọn nguyên liệu ảo. Chọn công thức cũng tự xác định nguyên liệu. Kéo ô nguyên liệu ra hoặc nhấp phải để hủy phân bổ; nút trao đổi bị khóa cho đến khi kéo/chọn lại nguyên liệu hoặc chọn lại công thức. Click trái ô nguyên liệu để chọn lại. Thả sai và hủy kéo không trừ vật phẩm.
6. **ĐÓNG** hoặc **Esc** giải phóng NPC và điều khiển. Việc kéo thả không tự thực hiện giao dịch.

## Scene và dữ liệu đã thiết lập

- Canvas mới `NPC Trading Canvas`: Screen Space Overlay, pixel perfect, CanvasScaler 1920×1080, GraphicRaycaster; panel khung WalnutFrame, ScrollRect danh sách, công thức, input/output ảo, 12 ô Inventory, tooltip, số lần, trạng thái và nút.
- Tái sử dụng component `TradingUI` cũ và bật GameObject chứa nó. Không tạo UI giao dịch thứ hai. Các con UI bị thiếu được tạo và gán reference thật.
- Tái sử dụng `DialogueManager`, `DialogueUI`, `NPCInteraction`, `NPCController`. Gán lại các reference bị trống. Tạo panel hội thoại, 2 choice và prompt E.
- NPC hiện có thêm `NPCMerchant`, merchantId `vung1-farmer`, tên Bác nông dân. Không tạo NPC mới.
- EventSystem dùng InputSystemUIInputModule. Texture khung/slot FarmTheme đã có Point Filtering; tái sử dụng font TMP FarmText hỗ trợ tiếng Việt.
- Asset mới trong `Assets/Data/Trading`: `wheat-sale`, `seed-buy`, `carrot-sale`, `barter`, `tool-mixed`, `FarmerDialogue`.
- Công thức mẫu: 10 lúa → 25 xu; 50 xu → 1 hạt cà rốt; 5 cà rốt → 15 xu; 10 lúa → 5 cà rốt; 3 cà rốt + 100 xu → 1 cuốc. Dùng vật phẩm thật đang có trong dự án; không thêm gỗ/quặng/đá giả.
- Dialogue mới được sao từ DialogueData NPC cũ, đổi lựa chọn dòng đầu sang action rõ ràng; asset hội thoại gốc được giữ nguyên.

## Cấu hình NPC và công thức

Tạo asset bằng **Create → FarmGame → Trade Offer**. Điền:

- `id`: ID ổn định (tự sinh nếu trống), `displayName`, `description`, `active`.
- `inputs` và `outputs`: mỗi phần tử gồm ItemData và quantity nguyên dương. Có thể có nhiều loại; mục trùng loại được cộng gộp khi kiểm tra.
- `moneyCost`, `moneyReward`: số tiền không âm; có thể kết hợp với cả inputs/outputs.
- `useLimit`: 0 không giới hạn; số dương là giới hạn tổng lượt của offer cho merchant đó.

Thêm `NPCMerchant` vào NPC, đặt `merchantId` duy nhất và ổn định cho từng NPC, tên và danh sách `offers`. Không đổi ID khi đã phát hành save. Gán DialogueChoice có `action = OpenTrading`; các lựa chọn khác dùng `NextDialogue` (giữ nextLineIndex cũ) hoặc `CloseDialogue`. Không so sánh choiceText. NPC không có offer kích hoạt sẽ ẩn lựa chọn OpenTrading. Builder **FarmGame → Trading → Configure current scene** dành cho Scene chưa cấu hình; không chạy lại trên Vung1 đã có Canvas. Có thể sửa trực tiếp Inspector của các đối tượng hiện có.

## Script tạo/sửa trong nhiệm vụ

Tạo:

- `Assets/Script/Trading/TradeOffer.cs`: asset công thức và TradeIngredient.
- `Assets/Script/Trading/NPCMerchant.cs`: dữ liệu thương nhân.
- `Assets/Script/Trading/TradeProgress.cs`: lượt sử dụng theo merchantId/offerId, API Capture/Restore.
- `Assets/Script/Trading/TradingService.cs`: kiểm tra, mô phỏng và commit nguyên tử.
- `Assets/Script/Trading/TradingViewFactory.cs`: tạo row/slot/label UI dùng chung.
- `Assets/Editor/TradingSceneBuilder.cs`: cấu hình Scene qua Editor và lưu reference.
- `Assets/Editor/TradingChecks.cs`: 23 kiểm tra hồi quy cô lập.
- `Assets/Tests/Editor/TradingTransactionTests.cs`: chạy bộ kiểm tra trong Unity Test Runner (reflection để giữ nguyên assembly gameplay).

Sửa:

- `TradingUI.cs`, `TradingSlotUI.cs`: giao diện offers, số lần, xác nhận, tooltip và drag ảo.
- `DialogueData.cs`, `DialogueManager.cs`, `NPCInteraction.cs`: action rõ ràng, chuyển Dialogue sang Trading, giữ NPC đứng yên.
- `Inventory/Inventory.cs`: snapshot nội bộ cho transaction; sửa RemoveItem để không trừ một phần khi thiếu; tránh overflow tính sức chứa và chặn DropItem số âm.
- `Economy/PlayerCurrency.cs`: commit nội bộ, chặn AddMoney tràn số, kiểm tra số tiền hợp lệ.
- `Player/PlayerMovement.cs`, `Inventory/UI/HotBarUI.cs`, `Inventory/UI/InventoryUI.cs`: khóa di chuyển, phím 1–6 và mở Inventory khi giao dịch.

Không sửa ItemData hay NPCController. `TradingSlotUI.Setup()` đã tồn tại từ đầu, không phát hiện lỗi thiếu hàm này. Hotbar giữ slot đang chọn và nhận refresh qua sự kiện Inventory hiện có.

## Tính toàn vẹn và tích hợp save

TradingService xác thực toàn bộ công thức, tiền, số lần và giới hạn; tạo bản mô phỏng Inventory sau khi trừ nguyên liệu rồi xếp đầu ra đúng maxStack. Chỉ commit sau khi tất cả hợp lệ. Inventory, ví và lượt dùng được cập nhật trước khi phát sự kiện; nếu lỗi trong commit thì phục hồi trạng thái trước. Callback UI lỗi không biến giao dịch thành thất bại giả; chặn gọi transaction lồng nhau trong lúc publish. Snapshot chỉ là dữ liệu tạm của transaction, không phải Inventory thứ hai.

Chưa có hệ thống save/load ra file trong dự án đã khảo sát. Không tạo hệ thống save thứ hai. `TradeProgress` gắn trên Player persistent, `Capture()` trả danh sách DTO (merchantId, offerId, count); `Restore()` xác thực và phục hồi danh sách, không giữ tham chiếu Scene Object. Khi bổ sung save hiện hữu sau này, lưu DTO cùng Inventory và PlayerCurrency; load trước khi mở giao dịch. Việc kiểm tra Capture/Restore đã chạy; lưu/đọc file sau khi khởi động lại game chưa được tích hợp.

## Bằng chứng kiểm thử

Unity 6000.3.24f1, Unity MCP, 2026-11-01.

- Unity Test Runner EditMode: `TradingTransactionTests.AtomicTradeRegressionSuite` **Passed**, 1 test chứa **23 kiểm tra**, 0 failed, 0 skipped. Job `06909bc33e634b97966bb2aba0c70124`.
- 23 kiểm tra bao gồm 4 dạng giao dịch, nhiều lần, thiếu tiền/nguyên liệu, RemoveItem không trừ một phần, Inventory đầy, tiêu thụ để giải phóng ô, maxStack, overflow tiền/số lượng, 0/âm, giới hạn, DTO restore, disabled offer, nguyên liệu trùng, trạng thái đồng nhất trong callback và chống reentrancy.
- Play Mode thực chạy: input E được queue qua Input System mở Dialogue; callback nút choice mở Trading, đóng Dialogue, hiển thị 5 offers và 12 slots.
- Mua x2 qua nút: 50.000 → 49.900 xu, thêm đúng 2 hạt giống. NPC isTalking=true, velocity=0; Player velocity=0. Inventory mở chồng bị chặn. Mở/đóng 10 lần không lỗi.
- Esc được queue qua Input System đóng đúng. Nút đóng giải phóng NPC. Chuyển Vung1 → Vung2 trong lúc Trading mở: cửa sổ đóng, đúng 1 Inventory/1 ví, giữ nguyên 2 hạt giống và 49.900 xu.
- Handler drag/drop trong Play Mode: hủy kéo, thả sai, kéo ô nguyên liệu ra khóa xác nhận, xác nhận khi đã hủy không đổi dữ liệu; kéo vật phẩm Inventory đúng vào lại cho phép xác nhận. Trao đổi sau đó trừ chính xác 10 lúa và cộng 25 xu.
- Console không có lỗi biên dịch/runtime ở các lần kiểm tra cuối; ảnh Game View ở `trading-ready.png` và `trading-final.png` (861×495, Canvas reference 1920×1080).

Giới hạn bằng chứng: UI được kích bằng Input System và Button/Pointer handler qua MCP; chưa có thao tác kéo chuột vật lý trọn luồng hay tự động hóa PlayMode bằng Unity Test Runner. Chưa kiểm thử đầy đủ mọi tỷ lệ màn hình/1920×1080 thực, cuộn danh sách dài, mọi font glyph, hoặc lỗi phần cứng trong commit. Không tuyên bố đã kiểm thử lưu file/khởi động lại vì dự án chưa có save file.

Không cần gán reference thủ công để thử Vung1. Các thao tác cấu hình NPC/công thức khác thực hiện theo hướng dẫn Inspector ở trên.

