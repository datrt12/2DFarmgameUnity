# Player — cuốc đất, gieo hạt và thu hoạch

Đã gán hệ thống mới cho Player trong `Assets/Vung1.unity` và `Assets/Prefabs/Player.prefab`.

## Sử dụng

1. Nhặt cuốc và chọn cuốc trên hotbar. Rê chuột lên đất canh tác rồi nhấp trái để cuốc.
2. Chọn hạt cà rốt hoặc hạt củ dền. Nhấp trái lên ô đã cuốc để gieo một hạt.
3. Cây chín đứng lại trên ruộng, có dấu vàng nhỏ. Nhấp trái để thu hoạch vào túi; có thể thu hoạch khi tay không hoặc đang chọn vật phẩm khác.

Khung xanh lá là cuốc được, xanh lam là gieo được, vàng là cây chín, đỏ là chưa thể thực hiện. Dòng gợi ý phía trên hotbar giải thích khi quá xa, bị vật cản, đất chưa cuốc, cây chưa chín hoặc túi đầy. Tầm với lấy từ `FarmSoilManager.MaxHoeDistance` — hiện là 1.5 đơn vị trong Vung1.

Khi thao tác bắt đầu, ô mục tiêu và vật phẩm/hạt giống được khóa cho tới khi động tác kết thúc. Di chuyển tạm dừng; đổi hotbar không làm chuyển thao tác sang ô/vật phẩm khác. Túi đồ, giao dịch, hội thoại và phần giao diện dưới chuột chặn thao tác thế giới.

## Animator

Controller đang dùng: `Assets/Animation/Player/Farming/PlayerFarm.controller`.

- 5 state: `Idle`, `Walk`, `Hoe`, `Plant`, `Harvest`.
- Mỗi state dùng blend tree bốn hướng, theo `LastInputX`, `LastInputY`.
- 20 clip: 8 clip đứng/đi và 12 clip thao tác.
- Trigger: `Hoe`, `Plant`, `Harvest`; `isWalking` chuyển đứng/đi.
- Animation Event `ApplyFarmAction` nằm ở tư thế chạm mục tiêu: khoảng 0.382 giây khi cuốc, 0.329 giây khi gieo, 0.360 giây khi thu hoạch.
- Thao tác trở về Idle, rồi tiếp tục Walk khi vẫn giữ phím di chuyển.

Các clip dùng sprite nhân vật gốc, keyframe chuyển động thân, tay và cuốc. Hierarchy `Visual/Body` tách phần hình khỏi Rigidbody2D/collider. `Visual/ToolReach/ToolPivot` là khớp cầm dụng cụ; điểm ToolTip được căn tới ô khóa khi cuốc chạm đất. Cuốc/tay được xếp trước hoặc sau thân theo hướng nhìn. Collider của Player không bị scale/xoay theo động tác.

Controller và clip đứng/đi cũ vẫn còn trong dự án để đối chiếu; Player đã chuyển sang controller mới.

## Xem trước

| Cuốc | Gieo | Thu hoạch |
| --- | --- | --- |
| ![Cuốc đất](hoe.gif) | ![Gieo hạt](plant.gif) | ![Thu hoạch](harvest.gif) |

[Cả bốn hướng](directional-actions.png) · [Cuốc và khung ô hợp lệ](target-and-hoe.png) · [Ô ngoài tầm](target-out-of-range.png)

Ảnh/GIF được render từ các clip Unity thực tế. Frame gốc xem trước nằm trong `Temp/PlayerFarming/Frames` trong phiên Unity hiện tại.

## Cơ chế

- `FarmInteractionTarget`: dùng chung phép đổi vị trí chuột sang ô, tầm với, vật cản, loại hạt và trạng thái cây cho cursor lẫn thao tác.
- `PlayerFarmActions`: điều phối animation, khóa mục tiêu và xác nhận đúng một lần qua Animation Event.
- `PlayerHeldItem`: tư thế cầm, thứ tự trước/sau người, tầm vung, tay gieo và nâng nông sản.
- `PlayerToolController` / `FarmPlantingController`: nhận chuột, chuyển yêu cầu sang cùng một bộ điều phối.
- `FarmCursor`: vẽ chính xác một ô và gợi ý; giữ ô khóa khi đang thao tác.
- `CropPlant`: chờ thu hoạch chủ động khi chín; túi đầy thì cây vẫn còn.
- `Inventory.CanAddItem`: kiểm tra đủ sức chứa trước khi thêm; thao tác thêm không nhận một phần rồi báo thất bại.
- Dữ liệu củ dền đã được sửa để liên kết đúng hạt củ dền, không dùng nhầm hạt cà rốt.

## Chỉnh sửa và kiểm tra

Lệnh `FarmGame > Player > Build Farming Animator and Tools` dựng lại controller, clip, rig và cursor mặc định, đồng thời cập nhật prefab trước scene để không tạo hai rig trùng nhau. Lệnh sẽ thay các chỉnh sửa thủ công trong các clip/controller do công cụ tạo. Nếu dựng lại theme UI bằng công cụ UI, chạy lại lệnh Player để nối gợi ý thao tác vào HUD mới.

`FarmGame > Player > Export Farming Preview Frames` xuất lại 168 frame của 12 clip thao tác.

`Assets/Editor/FarmActionPlayModeChecks.cs` chứa các kiểm tra tích hợp với Animator thật. Chạy `FarmActionPlayModeChecks.Start()` trong một phiên Play Mode mới; kiểm tra sử dụng vật phẩm/cây dữ liệu rút ngắn thời gian trong bộ nhớ, không lưu vật phẩm thử vào scene. Kết quả được ghi vào [validation.txt](validation.txt).

Đã kiểm tra 61 điều kiện: bốn hướng cuốc và clip tương ứng; không đổi đất/hạt/nông sản trước thời điểm chạm; khóa di chuyển; chống nhấp/impact lặp; hạt cuối cùng; đổi hotbar giữa động tác; cây chín không tự rơi; túi đầy không mất cây hoặc thêm một phần; loại cây củ dền; ngoài tầm; vật cản; UI chặn thao tác; hủy thao tác.
