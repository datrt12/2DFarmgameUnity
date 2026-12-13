# Sửa Sprite, nội thất 16×16, động vật trong nhà và camera

## Thay đổi đã thực hiện
- Sửa lại vùng cắt giường, tủ nhỏ, bàn, ghế, sofa, kệ, bếp và cây nội thất từ `townInterior..png`, loại phần rời của vật dụng bên cạnh.
- Sprite nội thất dùng **16 PPU**, Point filtering, Full Rect, không mipmap/compression. Đồ đạc có scale **(1,1,1)**; kích thước vật lý lấy từ kích thước ảnh thật chia 16.
- Tường ngoài phòng lát bằng Tilemap ô 16×16, vách dài dùng SpriteRenderer Tiled. Không kéo dài một tile thành cả bức tường.
- Vị trí đồ đạc căn theo bước 1/16 unit; điều chỉnh bàn/ghế, bếp và cây để không chồng kệ hoặc tường sau khi trả về kích thước gốc.
- Tất cả 100 cấu hình nội thất đã được cập nhật và kiểm tra lại.
- Ngoại thất, cây và các biến thể mùa giữ tỉ lệ ảnh gốc bằng uniform scale. Khi đổi Sprite mùa, hình vẽ được canh lại tại chân nhưng giữ kích thước/vị trí Collider. Đây là fit đồng tỉ lệ trong vùng thiết kế, không ép mọi ảnh lớn thành một ô 16×16.
- Rà ba Scene gameplay có trong dự án: `Assets/Vung1.unity`, `Assets/Vung2.unity`, `Assets/Scenes/Vung2.unity`. Vùng 1 có 2 Sprite trụ cổng bị scale lệch hai trục và đã sửa. Vùng 2 mới có 1.190 Sprite môi trường đã kiểm tra; Scene Vung2 trùng tên trong Scenes không có Sprite môi trường cần sửa.
- Kiểm tra 25 texture môi trường đang được tham chiếu trực tiếp ở Scene: đều đúng 16 PPU/Point/không mipmap/compression; không cần thay import settings của ảnh gốc. Không sửa scale của UI, Player/Animator, hiệu ứng bóng/ánh sáng chủ động.

## Chim, bướm và động vật nền
Nguyên nhân: spawner nhận diện Scene ngoài trời theo tên, trong khi nội thất dùng chung Scene Vung2. Nhánh sinh động vật bay chỉ dùng khung Camera, bỏ qua Tilemap nền nên vẫn sinh ở vùng nội thất x=1024.

- Thêm trạng thái dùng chung `GameplayEnvironment.IsIndoors`.
- Vào nhà: báo trạng thái trong nhà, ẩn và xóa động vật đang có, dừng bộ đếm và chặn SpawnEncounter/ground queries.
- Ra nhà hoặc unload Scene: giải phóng trạng thái; động vật ngoài trời hoạt động trở lại.
- Bổ sung nhận diện Tilemap Grass/Connected streets để động vật đi bộ và chim có thể dùng mặt đất thực của thị trấn.
- Có `IndoorEnvironmentArea` để các phòng khác có thể khai báo vùng trong nhà nếu được thêm sau này.

## Camera
- Các Cinemachine Camera khu vực của Vung1 hiện có Orthographic Size **4,6**.
- Camera ngoài trời Vung2 và khi rời nhà đều đổi từ 8 xuống **4,6**.
- Camera trong nhà giữ Follow và Confiner, giới hạn zoom theo cả chiều rộng phòng với tối thiểu tỉ lệ tham chiếu 16:9 để không lộ vùng trống ngoài tường.

## Kiểm thử đã chạy trong Unity 6000.3.24f1
- `playmode-results.txt`: PASS. Vào/ra 100 nhà, kiểm tra native scale, kích thước 16 PPU, spawn an toàn, không còn động vật trong nhà và mọi lần ra cửa đều phục hồi camera 4,6.
- Kiểm tra động vật vẫn sinh được ở ngoài trước khi vào nhà, sau đó mọi lần gọi SpawnEncounter trong nhà trả về 0 và AliveCount bằng 0.
- Kiểm tra đủ bốn mùa: Sprite đúng mùa, toàn bộ binding môi trường không còn scale lệch hai trục; Collider/spawn và dữ liệu Player giữ nguyên.
- Ba lượt chuyển Scene hai chiều vẫn PASS, giữ Player/Canvas/Inventory/Currency/Hotbar.
- `pixel-wildlife-results.xml`: **4/4 kiểm thử động vật có sẵn PASS**, gồm tự sinh theo thời gian, cả hai Scene, tránh nước/vật cản và vòng đời động vật.
- `pixel-map-audit.json`: chi tiết kiểm tra map và texture.
- `interior.png`: ảnh render Camera thật sau sửa, không có Canvas overlay. Cần đi quanh phòng để xem các đồ đạc ngoài khung Camera hiện tại.
- Log: `pixel-build.log`, `pixel-playmode.log`, `pixel-wildlife.log`, `pixel-direct.log`.

## File chính
Mới: `PixelArtGeometry.cs`, `GameplayEnvironment.cs`, `IndoorEnvironmentArea.cs`, `MapPixelRepair.cs`.
Sửa: `TownRuntime.cs`, `TownSeasonController.cs`, `TownSeasonLibrary.cs`, `TownBuilderEditor.cs`, `TownOrganicBuilder.cs`, `TownIntegrationChecks.cs`, `AmbientWildlifeSpawner.cs`.
Scene: Vung1 (hai trụ cổng), Vung2 (Sprite/camera/binding); TownDefinition và ảnh cắt nội thất được bake lại. Không thay bố cục nhà/đường hoặc hệ thống lịch và hiệu ứng hạt.

Bản sao trước sửa: `Docs/Town/PixelFixBackup`. Kiểm thử dùng bản sao project riêng; Scene, asset và meta đã kiểm tra được chép về project chính, có manifest SHA-256.

## Cách xem
Dừng Play Mode, mở lại `Assets/Vung2.unity` rồi Play để nạp Scene và script mới. Những thay đổi trong phiên Play cũ không đại diện cho bản Scene đã sửa trên đĩa.

Chưa có benchmark standalone hoặc kiểm tra trên mọi độ phân giải. Kiểm tra cửa dùng cùng API Enter/Exit với phím E; không mô phỏng đi bộ qua từng căn bằng bàn phím.

## Xác nhận áp dụng
Đã chép hai Scene, dữ liệu nhà, Sprite và meta từ project kiểm thử về project chính. `pixel-applied-manifest.json` xác nhận **220 file khớp SHA-256** với bản đã kiểm tra. Scene Vung2 lưu `OrthographicSize: 4.6` và `exteriorZoom: 4.6`.
