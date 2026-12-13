from pathlib import Path
import re,json,math,hashlib
from collections import Counter
from docx import Document
from docx.shared import Inches,Pt,Cm,RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT
from PIL import Image,ImageDraw,ImageFont

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Docs/Audit20261103'
DOC=ROOT/'Bao_cao_chuc_nang_FarmGame.docx'
sources={p.relative_to(ROOT).as_posix():p.read_text(encoding='utf-8-sig') for base in ['Assets/Script','Assets/Editor','Assets/Tests'] for p in (ROOT/base).rglob('*.cs')}
guids={}
for p in (ROOT/'Assets').rglob('*.meta'):
    m=re.search(r'^guid: (\w+)',p.read_text(encoding='utf-8-sig',errors='replace'),re.M)
    if m:guids[m[1]]=p.with_suffix('').relative_to(ROOT).as_posix()
def ref(name,method=None):
    paths=[p for p in sources if Path(p).name==name+'.cs']
    if not paths:return name+' chưa có script'
    p=paths[0]; lines=sources[p].splitlines(); n=1
    if method:
        n=next((i for i,l in enumerate(lines,1) if method in l),1)
    return f'{p}:{n}'+('  '+method if method else '')
def asset(p):
    s=(ROOT/p).read_text(encoding='utf-8-sig')
    d={}
    for k,v in re.findall(r'^  (\w+): ?(.*)$',s,re.M):
        v=v.strip()
        if v.startswith('{'):
            d[k]={a:(int(b) if re.fullmatch(r'-?\d+',b) else b) for a,b in re.findall(r'(\w+): ([\w-]+)',v)}
        elif re.fullmatch(r'-?\d+(?:\.\d+)?',v):d[k]=float(v) if '.' in v else int(v)
        elif v=='[]':d[k]=[]
        else:d[k]=re.sub(r'\\u([0-9a-fA-F]{4})|\\x([0-9a-fA-F]{2})',lambda m:chr(int(m[1] or m[2],16)),v.strip('"'))
    for key in ['inputs','outputs']:
        m=re.search(r'^  '+key+r':\s*\n((?:  - .*\n|    .*\n)*)',s,re.M)
        if m:d[key]=[{'item':{'guid':g},'quantity':int(n)} for g,n in re.findall(r'guid: (\w+).*\n    quantity: (\d+)',m[1])]
    return d
items=[(p.relative_to(ROOT).as_posix(),asset(p.relative_to(ROOT))) for p in (ROOT/'Assets/Data/Item').glob('*.asset')]
crops=[(p.relative_to(ROOT).as_posix(),asset(p.relative_to(ROOT))) for p in (ROOT/'Assets/Data/Crop').glob('*.asset')]
offers=[(p.relative_to(ROOT).as_posix(),asset(p.relative_to(ROOT))) for p in (ROOT/'Assets/Data/Trading').glob('*.asset') if p.name!='FarmerDialogue.asset']

# Native document annotations preserve screenshot pixels; arrows are outside the game frame.
font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',18)
bold=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',18)
def annotated(filename,notes):
    src=Image.open(OUT/filename).convert('RGB'); w,h=src.size
    im=Image.new('RGB',(w,h+len(notes)*34+20),'white');im.paste(src,(0,0));d=ImageDraw.Draw(im)
    for i,(text,x,y) in enumerate(notes,1):
        yy=h+12+(i-1)*34
        d.text((15,yy),f'{i}. {text}',font=font,fill='#202020')
        # Number marker and short pointing arrow in the screenshot.
        sx=max(18,min(w-18,x-55));sy=max(20,y-35)
        d.line((sx+12,sy+10,x,y),fill='#D53B25',width=3)
        angle=math.atan2(y-(sy+10),x-(sx+12))
        d.polygon([(x,y),(x-12*math.cos(angle-.5),y-12*math.sin(angle-.5)),(x-12*math.cos(angle+.5),y-12*math.sin(angle+.5))],fill='#D53B25')
        d.ellipse((sx-12,sy-12,sx+12,sy+12),fill='white',outline='#D53B25',width=2)
        d.text((sx-5,sy-10),str(i),font=bold,fill='#A02718')
    target=OUT/(Path(filename).stem+'-annotated.png');im.save(target);return target

features=[]
def feature(title,status,data,code,plugins,flow,gaps,steps,accept,image=None):
    features.append(dict(title=title,status=status,data=data,code=code,plugins=plugins,flow=flow,gaps=gaps,steps=steps,accept=accept,image=image))
feature('Di chuyển và trạng thái nhân vật','Đã triển khai lõi',
 'PlayerMovement lưu moveSpeed mặc định 5, moveInput, Facing bốn hướng; Rigidbody2D và Animator nhận vận tốc và tham số InputX, InputY, LastInputX, LastInputY, isWalking. Player.cs chỉ còn biến numCarrot và chưa đại diện cho một hệ thống chỉ số nhân vật.',
 [('PlayerMovement','public void Move'),('PlayerMovement','private void Update'),('Player','numCarrot')],
 'Input System 1.20.0; Rigidbody2D và Collider2D của Physics 2D; Animator của Animation.',
 'InputAction gọi Move → lưu vector → Update giới hạn độ lớn vector để tránh chạy chéo nhanh → cập nhật vận tốc và hướng. Túi đồ, lịch, giao dịch và thao tác làm nông khóa di chuyển.',
 'PlayerMovement chưa kiểm tra DialogueManager.IsDialogueOpen nên hội thoại chưa có cùng quy tắc khóa di chuyển. Chưa có stamina, HP, chạy nhanh hay cấu hình phím trong game. Mở Inventory trong khi Dialogue mở cũng chưa bị InventoryUI chặn.',
 ['Thống nhất điều kiện khóa điều khiển cho mọi cửa sổ bằng một nguồn trạng thái chung.','Kiểm tra PlayerInput và action map trên Player prefab; bổ sung test hội thoại và các tổ hợp mở cửa sổ.','Nếu cần chỉ số nhân vật, định nghĩa dữ liệu HP và năng lượng cùng luật tiêu hao trước khi thêm giao diện.'],
 'Đi bốn hướng và đường chéo đúng tốc độ; khi một cửa sổ cần khóa điều khiển đang mở thì vận tốc bằng 0; đóng cửa sổ khôi phục đúng.',image='01-game.png')
feature('Dữ liệu và danh mục vật phẩm','Đã có dữ liệu nhưng chưa đồng bộ toàn bộ',
 'ItemData là ScriptableObject gồm itemID, itemName, icon, description, maxStack, collectablePrefab, itemCategory, toolType, buyPrice, sellPrice. ItemStack gồm item và quantity. Có 14 ItemData: 11 nông sản, 2 hạt giống và 1 cuốc; chỉ 2 CropData.',
 [('ItemData','public class'),('ItemStack','public class'),('ItemCategory',None),('ToolType',None)],
 'ScriptableObject và Sprite có sẵn trong Unity; sprite import thuộc bộ 2D. Không có dịch vụ dữ liệu ngoài trong luồng này.',
 'Asset trong Assets/Data/Item được tham chiếu trực tiếp bởi Inventory, Collectable, CropData và TradeOffer. Giá trên bảng thông tin túi đọc ItemData.SellPrice; giao dịch đọc giá trong TradeOffer.',
 'Các mô tả về nấu ăn, gia súc, năng lượng, mật ong và chế tạo là nội dung mô tả asset, chưa chứng minh đã có gameplay tương ứng. Hoe dùng ID hue; không tự đổi ID nếu sau này đã có save. BeetrootSeed đang trỏ prefab BettrootCollectable thay vì prefab hạt riêng. Nhiều nông sản giá bằng 0 và không có prefab nhặt/thả.',
 ['Lập quy ước ID ổn định, kiểm tra trùng ID và tham chiếu item của từng collectablePrefab.','Sửa prefab của BeetrootSeed, thêm prefab còn thiếu nếu cho phép thả loại đó.','Đồng bộ mô tả và giá với luật gameplay thực tế; thêm validator chạy trước build.'],
 'Mọi ID duy nhất; thả và nhặt lại cùng loại cùng số lượng; dữ liệu mô tả không cam kết chức năng chưa triển khai.')
feature('Túi đồ và ngăn xếp','Đã có lõi nhưng có lỗi chặn giao dịch',
 'Inventory có slotCount = 12, List<ItemStack> items, OnInventoryChanged; CanAddItem tính sức chứa bằng long, AddItem và RemoveItem kiểm tra đủ trước khi thay đổi. Prefab hiện chứa 11 loại nông sản mỗi loại 10 và ô thứ 12 item=null, quantity=0.',
 [('Inventory','InitializeInventory'),('Inventory','public bool CanAddItem'),('Inventory','public bool RemoveItem'),('Inventory','CaptureTradeSnapshot'),('TradingService','Inventory có dữ liệu không hợp lệ')],
 'MonoBehaviour và serialization Unity; không dùng Unity Services Economy để quản lý túi.',
 'Awake chuẩn hóa số ô, các thao tác thêm/xóa phát OnInventoryChanged, UI và hotbar cập nhật qua sự kiện. Giao dịch sao chép túi để mô phỏng trước khi commit.',
 'Lỗi xác nhận trực tiếp ngày 03/11/2026: ô trống deserialize thành ItemStack không null nhưng item=null. CaptureTradeSnapshot giữ lại đối tượng đó; TradingService.Plan từ chối mọi stack không null mà item=null. Vì thế giao dịch đang hiện lỗi dù còn một ô trống. GetItems trả List có thể sửa trực tiếp nên code khác có thể bỏ qua bất biến và sự kiện.',
 ['Chuẩn hóa stack trống về null ở InitializeInventory và CaptureTradeSnapshot hoặc thống nhất biểu diễn ô trống trong Plan.','Bổ sung regression test dùng đúng dữ liệu deserialize của Player prefab và mở giao dịch từ scene thật.','Hạn chế sửa List trực tiếp; cung cấp API snapshot chỉ đọc và các hàm đổi dữ liệu có kiểm tra.'],
 'Với đúng 11 stack ban đầu và một ô trống, mua hạt thành công; túi đầy hoặc thiếu nguyên liệu không bị trừ một phần.',image='02-inventory.png')
feature('Giao diện túi đồ và hotbar','Đã triển khai lõi',
 'InventoryUI giữ panel và 12 slot; HotbarUI quản lý 6 slot đầu, selectedIndex và OnSelectedItemChanged; FarmInventoryPresentation giữ focus, thông tin chi tiết, safeArea và số ô đã dùng. Theme tại Assets/UI/FarmTheme.',
 [('InventoryUI','public void SetOpen'),('HotBarUI','public void SelectSlot'),('InventorySlotUI','public void SetItem'),('FarmInventoryPresentation','private void ShowItem')],
 'uGUI 2.0.0; TextMeshPro qua TMPro; InputSystemUIInputModule và EventSystem; CanvasScaler.',
 'Tab mở/đóng, Esc đóng; phím 1–6 hoặc click chọn ô nhanh; hover hiện tên, mô tả, số lượng và giá. Presentation sống qua scene bằng DontDestroyOnLoad.',
 'Sáu slot đầu của cấu hình hiện tại đều là nông sản; cuốc và hạt được nhặt vào ô sau nên không tự xuất hiện trên hotbar. InventorySlotUI chỉ xử lý hover/click; chưa có kéo đổi chỗ, chia stack hoặc chuyển vật phẩm từ ô 7–12 lên 1–6. Chưa kiểm chứng đầy đủ luồng người chơi lấy công cụ với túi mẫu hiện tại.',
 ['Thêm thao tác đổi vị trí hoặc gán vật phẩm vào hotbar bằng API Inventory.','Bố trí cuốc và hạt vào các ô nhanh khi bắt đầu một game mới hoặc cung cấp hướng dẫn chuyển đồ.','Kiểm tra layout, focus bàn phím và các tổ hợp cửa sổ ở nhiều tỷ lệ màn hình.'],
 'Người chơi có thể đưa công cụ/hạt bất kỳ trong túi lên hotbar mà không cần Inspector; icon, số lượng và vật cầm cập nhật đồng bộ.')
feature('Nhặt và thả vật phẩm','Nhặt đã có và thả chưa tích hợp đầy đủ',
 'Collectable giữ ItemData và quantity; DropItem giữ inventory, selectedSlot mặc định -1, dropDistance = 1. Inventory.DropItem dựa vào collectablePrefab, trừ stack rồi Instantiate một prefab cho mỗi đơn vị.',
 [('Collectable','OnTriggerEnter2D'),('DropItem','Input.GetKeyDown'),('DropItem','public void SelectSlot'),('Inventory','public bool DropItem')],
 'Physics 2D trigger và Instantiate của Unity. DropItem dùng Legacy Input, trong khi activeInputHandler của ProjectSettings hiện bằng 1 và gameplay dùng Input System mới.',
 'Chạm trigger có tag Player → gọi AddItem → chỉ Destroy vật phẩm thế giới khi thêm thành công. Thả yêu cầu chọn slot trước và tạo vật phẩm phía transform.up.',
 'Không tìm thấy DropItem đang hoạt động trong Play Mode khảo sát; chưa thấy hotbar gọi DropItem.SelectSlot. Phím Q còn là code TEST và dùng input cũ. Nếu bật component trong cấu hình chỉ Input System mới, cần thay API input. Mỗi prefab phải chứa đúng item và quantity=1 để không nhân bản sai số lượng.',
 ['Chuyển Q thành InputAction hoặc Keyboard.current và nối selectedIndex với hotbar.','Chặn thả khi UI hoặc animation khóa điều khiển; lấy hướng thả từ PlayerMovement.Facing.','Xác thực prefab và vị trí hợp lệ trước khi trừ; xử lý lỗi Instantiate và thời gian trì hoãn nhặt lại.'],
 'Thả một món rồi nhặt lại giữ nguyên loại và tổng số lượng; không thả xuyên tường hoặc nhân bản; Q hoạt động trong bản build.')
feature('Xác định ô và con trỏ canh tác','Đã triển khai lõi',
 'FarmTarget chứa Cell, Center, Kind, Visible, Valid, Hint, Crop và Plant. FarmInteractionTarget giữ ground, soil, crops, hotbar, inventory, cropCatalog; tầm với đọc MaxHoeDistance mặc định 1.5. FarmCursor lưu tile cursor và nhãn gợi ý.',
 [('FarmInteractionTarget','public bool InputBlocked'),('FarmInteractionTarget','public FarmTarget EvaluateCell'),('FarmCursor','public void RenderTarget')],
 'Tilemap; Physics2D.LinecastAll; EventSystem.RaycastAll; Input System Mouse; uGUI và TMP.',
 'Vị trí chuột → tia Camera.main → mặt phẳng z=0 → WorldToCell → kiểm tra đất, tầm với, vật cản, cây, hạt và sức chứa. Cursor dùng cùng kết quả với thao tác thật; màu xanh lá là cuốc, xanh lam gieo, vàng thu hoạch, đỏ không hợp lệ.',
 'Cần kiểm chứng cursor sau chuyển scene và các raycast UI; Vung2 chỉ làm nông được khi có đủ FarmSystem và ground phù hợp. Việc vẽ cursor không tự chứng minh thao tác đã commit.',
 ['Thêm kiểm thử mục tiêu ở góc ô, sau vật cản và khi camera blend.','Kiểm tra bind lại scene, vật phẩm cuối cùng, UI phủ lên ruộng và ô không có tile.','Giữ mọi luật hợp lệ tại EvaluateCell để cursor và thao tác không tách logic.'],
 'Mọi ô hiển thị hợp lệ đều được thực hiện đúng khi điều kiện không đổi; ô đỏ không đổi đất, cây hoặc túi.')
feature('Cuốc đất và hoàn nguyên đất','Đã triển khai lõi',
 'FarmSoilManager giữ farmableTilemap, soilStateTilemap, tilledSoilTile, revertTime mặc định 10 giây và Dictionary<Vector3Int,Coroutine> revertTasks. Giá trị thực tế từng scene đọc từ Inspector.',
 [('FarmSoilManager','public bool TryHoe'),('FarmSoilManager','RevertAfterDelay'),('FarmSoilManager','CancelRevertTimer'),('PlayerFarmActions','case FarmActionKind.Hoe')],
 'Tilemap và TileBase; coroutine và WaitForSeconds; Animator Animation Event.',
 'Cuốc đặt tile đất đã xới rồi bắt đầu timer. Gieo cây hủy timer; lấy cây khỏi ô gọi OnCropRemoved để timer chạy lại. ApplyFarmAction chỉ commit đúng một lần ở thời điểm chạm cuốc.',
 'Timer đất dùng WaitForSeconds còn sinh trưởng cây dùng FarmGameTime.TotalGrowthSeconds. FarmGameTime.Pause không tự dừng timer đất dù dừng tăng trưởng. Chưa serialize trạng thái đất và thời gian còn lại khi rời scene.',
 ['Quyết định đất dùng thời gian gameplay hay lịch và đồng bộ cách pause.','Lưu danh sách ô đã cuốc và deadline còn lại theo scene ID.','Thử gieo sát lúc timer hết và chuyển scene khi đất đang chờ hoàn nguyên.'],
 'Đất có cây không tự biến mất; đất trống hoàn nguyên đúng thời gian; pause và load tuân theo cùng đặc tả.')
feature('Gieo hạt và đăng ký cây','Đã triển khai hai loại cây',
 'FarmCropManager giữ cropPrefab, farmableTilemap, farmSoilManager và Dictionary<Vector3Int,CropPlant>. Hai asset CarrotCrop và beetrootCrop nối hạt tương ứng; FarmStartingCrops giữ crop, cells, editorPreview để tạo sáu cây khởi đầu.',
 [('FarmPlantingController','private void Update'),('FarmCropManager','public bool TryPlant'),('PlayerFarmActions','case FarmActionKind.Plant'),('FarmStartingCrops','private void Start')],
 'Prefab và ScriptableObject; Tilemap; Input System; coroutine và Animator.',
 'Chọn hạt ở hotbar → kiểm tra ô đất đã cuốc chưa có cây → chạy animation → TryPlant → trừ đúng một hạt ở slot khóa. Nếu không trừ được thì loại bỏ cây vừa tạo. Cây khởi đầu được tạo như cây thường và tắt hình preview.',
 'Các loại nông sản khác mới là ItemData và sprite; chưa có seed/CropData đầy đủ. Runtime còn một object CropPlant có Data=null ở (2.90,-5.83), ngoài sáu cây cà rốt được đăng ký. Đây là object dư cần kiểm tra, chưa phải cây chơi được.',
 ['Kiểm tra và xóa hoặc cấu hình object CropPlant dư trong scene bằng Inspector.','Với mỗi cây mới, thêm ItemData hạt, CropData đủ sáu sprite, harvestItem và đưa vào cropCatalog.','Giải quyết đường đưa hạt từ túi vào hotbar; kiểm thử hạt cuối cùng và rollback.'],
 'Mỗi lần gieo thành công trừ đúng một hạt và thêm đúng một cell; không trồng chồng; scene không có CropPlant thiếu Data.')
feature('Sinh trưởng và thu hoạch','Đã triển khai lõi nhưng chưa lưu cây',
 'CropData: growthSprites[6], stageDuration, harvestItem, harvestAmount, matureDropDelay. Hai cây hiện stageDuration=3, harvestAmount=1, matureDropDelay=0. CropPlant lưu currentStage, cell, IsMature, harvested và marker chín.',
 [('CropPlant','private IEnumerator GrowCrop'),('CropPlant','public bool TryHarvest'),('FarmGameTime','GrowthMultiplier')],
 'SpriteRenderer, coroutine, Unity Animation; clock tự viết. Không có plugin trồng trọt thương mại.',
 'Tăng từ stage 0 đến 5 bằng chênh TotalGrowthSeconds; ban đêm x1.2. Với cấu hình hiện tại, mất khoảng 15 giây tăng trưởng ban ngày đến chín, không phải 1–3 ngày như mô tả Carrot. Cây chín ở lại, click thu vào túi sau CanAddItem; túi đầy giữ cây.',
 'Không có dữ liệu độ ẩm, tưới nước, sâu bệnh, phân bón hay điều kiện mùa. Dictionary cây và coroutine thuộc scene; chưa có snapshot theo scene nên chưa bảo toàn cây tự trồng khi unload. Các mô tả năng suất ngẫu nhiên của khoai tây chưa có code.',
 ['Chốt thời gian sinh trưởng thật rồi đồng bộ description và stageDuration.','Tạo DTO cây gồm sceneId, cell, cropId, stage và phần tiến độ còn lại; phục hồi trước khi bắt đầu GrowCrop.','Nếu thêm tưới/mùa/phân bón, đặt luật trong dữ liệu và test với pause, ngày mới và load.'],
 'Thu hoạch lặp chỉ nhận một lần; túi đầy không mất cây; rời và quay lại scene hoặc khởi động lại giữ đúng giai đoạn cây.',image='06-crops.png')
feature('Animation làm nông và vật cầm','Đã triển khai lõi',
 'PlayerFarmActions lưu LockedTarget, lockedItem, lockedSlot, IsBusy, committed, duration và started. HoeDuration=.72, PlantDuration=.62, HarvestDuration=.68. PlayerHeldItem giữ toolPivot, reachOffset, toolTip, grip, actionArm và renderer.',
 [('PlayerFarmActions','public bool TryActOnCell'),('PlayerFarmActions','public void ApplyFarmAction'),('PlayerFarmActions','public void CancelAction'),('PlayerHeldItem','private void LateUpdate'),('FarmActionFeedback','public static void Emit')],
 'Animator, Blend Tree và Animation Event; SpriteRenderer và SortingGroup. Controller Assets/Animation/Player/Farming/PlayerFarm.controller.',
 'Khóa mục tiêu ở đầu animation → hướng nhân vật tới ô → khóa di chuyển → trigger Hoe/Plant/Harvest → Animation Event xác nhận một lần → hiệu ứng sáu hạt nhỏ → kết thúc về idle. Rig tay/cuốc xếp trước hoặc sau thân theo hướng.',
 'Có bộ FarmActionPlayModeChecks và tài liệu cũ ghi 61 điều kiện; lần khảo sát này không chạy lại bộ thay đổi túi/cây đó. Chưa có âm thanh hành động và chưa có clip chức năng cho các công cụ ngoài cuốc.',
 ['Chạy FarmActionPlayModeChecks.Start trong phiên Play mới trước mỗi lần thay Animator.','Kiểm tra mọi clip bốn hướng có ApplyFarmAction đúng một lần và vị trí ToolTip hợp lý.','Thêm âm thanh và các công cụ mới sau khi có luật gameplay tương ứng.'],
 'Không đổi trạng thái trước impact; đổi hotbar giữa động tác không đổi mục tiêu; cancel và disable không gây commit muộn.')
feature('Đồng hồ lịch và mùa','Đã triển khai và kiểm thử lõi',
 'FarmGameTime là singleton persistent; GameDate dùng Gregorian năm 1–9999. GameTimeState gồm date, hour, minute, minuteFraction, totalGrowthSeconds, realSecondsPerGameMinute, paused. Mặc định 06:00 ngày 01/03/2026, 1 giây/phút; 24 phút gameplay/ngày.',
 [('FarmGameTime','private static void Bootstrap'),('FarmGameTime','public void Advance'),('FarmGameTime','public void ImportState'),('GameDate','public struct'),('CalendarUI','public void Open'),('GameTimeUI',None)],
 'Resources.Load prefab FarmTimeSystem; DontDestroyOnLoad; TMP và uGUI; Input System; Unity Test Framework để kiểm thử.',
 'Clock phát Minute/Hour/Day/Month/Year/Season/StateChanged; HUD đọc cùng clock. Phím L mở lịch 42 ô, duyệt tháng không đổi ngày thật. Mùa theo nhóm tháng 1–3, 4–6, 7–9, 10–12. Lịch khóa điều khiển nhưng không tự pause thời gian.',
 'Có ExportState/ImportState nhưng chưa ghi file save. SeasonChanged hiện là dữ liệu/sự kiện; chưa có mùa thay tile, thời tiết hay luật cây. Cần phục hồi clock cùng cây để không sai baseline tăng trưởng.',
 ['Tích hợp GameTimeState vào một save tổng hợp với cây và đất.','Định nghĩa rõ pause của từng cửa sổ và mọi hệ thống sử dụng clock.','Khi cần tác động theo mùa, đăng ký SeasonChanged và kiểm thử ở ranh giới tháng/năm.'],
 'Đạt 24 ca GameDate và 30 kiểm tra clock/UI; load đồng bộ ngày/giờ, phút lẻ và tăng trưởng; chỉ có một clock qua scene.',image='03-calendar.png')
feature('Hiệu ứng ngày đêm và âm thanh','Ngày đêm đã có và âm thanh ở mức cấu hình scene',
 'FarmTimePresentation có mảng 11 mốc giờ/màu, worldTint, kim giờ/phút và các nhãn; worldTint là Image phủ cảnh dưới HUD. Audio hiện tìm thấy Assets/Audio/BGM/Fire Keepers.mp3 và object BGM trong Vung1.',
 [('FarmTimePresentation','private readonly float[] hours'),('FarmTimePresentation','private void LateUpdate')],
 'uGUI Image và Canvas; AudioSource/AudioClip của module Audio; không tìm thấy script quản lý mixer riêng trong mã gameplay.',
 'LateUpdate nội suy màu theo giờ và cập nhật safe area, kim đồng hồ, nhãn tốc độ cây. Ban đêm được xác định hour < 6 hoặc >=18. Nhạc dựa vào cấu hình AudioSource của scene.',
 'Ngày đêm là lớp tint giao diện, chưa phải ánh sáng vật lý, thời tiết hay lịch NPC. Chưa có menu âm lượng, mixer, âm thanh bước chân/cuốc/gieo/thu hoạch hoặc crossfade nhạc khi chuyển vùng được triển khai trong script.',
 ['Kiểm tra AudioSource, loop và volume từng scene trong Inspector.','Tạo AudioMixer và nhóm BGM/SFX nếu cần điều chỉnh riêng, lưu setting.','Thêm sự kiện âm thanh tại impact và kiểm tra không phát đôi khi spam thao tác.'],
 'HUD rõ ở ngày và đêm; đổi scene không chồng nhạc; âm lượng có thể điều chỉnh và duy trì theo thiết kế.')
feature('NPC đi lại và hội thoại','Đã triển khai lõi',
 'NPCController giữ moveSpeed=2, wanderArea, minWaitTime=1, maxWaitTime=3, arriveDistance=.1, targetPosition, waitTimer và isTalking. DialogueData chứa npcName, portrait, lines; mỗi line có text và choices gồm text, action, nextLineIndex.',
 [('NPCController','ChooseRandomTarget'),('NPCInteraction','public void StartInteraction'),('DialogueManager','public void StartDialogue'),('DialogueManager','private void SelectChoice'),('DialogueUI',None)],
 'Physics 2D và Animator; TMP, uGUI Button và coroutine typewriter; Input System phím E.',
 'NPC chọn điểm trong wanderArea; trigger Player đặt nearbyNPC; E bắt đầu hoặc hiện hết chữ. Choice action phân biệt NextDialogue, OpenTrading, CloseDialogue. Khi hội thoại/giao dịch mở NPC SetTalking(true).',
 'Di chuyển NPC là chọn điểm và đi thẳng, chưa có hệ thống tìm đường vượt vật cản hay lịch sinh hoạt. PlayerMovement chưa khóa theo hội thoại. Số nút choice bị giới hạn bởi mảng gán trong scene; chưa có quest, friendship hay lưu nhánh hội thoại.',
 ['Thống nhất khóa player và cửa sổ trong Dialogue, Inventory, Calendar và Trading.','Thêm validator chỉ số nextLineIndex và số choice so với số button.','Nếu cần NPC tìm đường/lịch sinh hoạt, triển khai dữ liệu lịch và xử lý vật cản riêng.'],
 'E và mọi lựa chọn hoạt động; NPC dừng và tiếp tục đúng; không thể vừa điều khiển nhân vật vừa mở cửa sổ trái luật.',image='04-dialogue.png')
feature('Tiền và HUD kinh tế','Có lỗi cấu hình hai ví trên cùng Player',
 'PlayerCurrency giữ int money và OnMoneyChanged, API AddMoney, SpendMoney, HasEnoughMoney, SetMoney. Runtime khảo sát có đúng một PlayerPersistence nhưng hai PlayerCurrency trên cùng GameObject Player: 50.000 và 500 xu; HUD chụp hiển thị 500 xu.',
 [('PlayerCurrency','public void AddMoney'),('PlayerCurrency','public bool SpendMoney'),('MoneyUI','private void FindPlayer'),('CurrencyTest','public void AddTestMoney')],
 'MonoBehaviour và TMP; Unity Services Economy 3.5.4 chỉ có trong manifest, chưa thấy gameplay gọi dịch vụ đó.',
 'MoneyUI tìm Player rồi GetComponent<PlayerCurrency>; giao dịch và phím thử cũng lấy component từ Player. AddMoney kiểm tra tràn int, SpendMoney từ chối không đủ tiền.',
 'Hai component cùng kiểu trên cùng Player khiến lựa chọn ví phụ thuộc component được lấy. Scene có giá trị 50.000 còn prefab mặc định 500; không được coi đây là một ví thống nhất. Không có cơ chế đồng bộ cloud hay bảo vệ giao dịch server.',
 ['Giữ một PlayerCurrency hợp lệ trên prefab và scene, xử lý override thừa bằng Inspector; cân nhắc DisallowMultipleComponent.','Cho HUD, TradingUI và test dùng cùng instance rõ ràng; thêm assertion mỗi Player đúng một ví.','Chốt tiền khởi đầu theo cấu hình new game và lưu vào save tổng hợp.'],
 'GetComponents<PlayerCurrency>().Length bằng 1; HUD và giao dịch cùng số dư trước và sau mỗi giao dịch; reload không đổi nguồn ví.')
feature('Giao dịch NPC và kéo thả nguyên liệu','Lõi giao dịch được kiểm thử nhưng scene hiện bị chặn',
 'NPCMerchant chứa merchantId, merchantName, offers; TradeOffer chứa id, displayName, description, active, inputs/outputs, moneyCost/moneyReward, useLimit. TradeProgress chứa merchantId, offerId và count. TradingUI giữ Selected, Count 1–999 và clearedInputs.',
 [('TradeOffer',None),('NPCMerchant',None),('TradingService','private static bool Plan'),('TradingService','public static bool Execute'),('TradingUI','public void Confirm'),('TradingSlotUI','public void OnBeginDrag'),('TradeProgress','public void Restore')],
 'ScriptableObject; uGUI ScrollRect/Button/Image; TMP; EventSystem pointer/drag handlers và Input System. Giao dịch là C# cục bộ, không dùng Services Economy.',
 'Chọn offer → Plan gộp nguyên liệu, kiểm tiền/lượt, mô phỏng túi sau tiêu thụ và xếp đầu ra → Execute cập nhật túi, tiền, lượt rồi phát sự kiện. Kéo chỉ chọn tham chiếu ảo, không trừ đồ. Esc/Đóng giải phóng NPC.',
 '25/25 EditMode vẫn PASS nhưng scene thật hiện thông báo Inventory có dữ liệu không hợp lệ do ô trống deserialize. Hai ví cũng cần xử lý. Giá công thức khác ItemData: 5 cà rốt bán 15 xu so với SellPrice 110/món; mua hạt 50 so với BuyPrice 300. Chưa có save lượt ra file, kiểm thử kéo chuột vật lý và build thực.',
 ['Sửa chuẩn hóa ô trống và hai ví trước khi đánh dấu giao dịch hoàn tất.','Chọn một nguồn giá hoặc thể hiện rõ tỷ giá riêng của NPC; không để UI gây hiểu nhầm.','Thêm test scene thật, mua/bán nhiều lần, full inventory, kéo sai/hủy, merchant disabled và đổi scene.','Lưu TradeProgress.Capture cùng túi và ví; Restore trước khi mở giao dịch.'],
 'Vào Play từ Vung1 mua hạt bằng UI thành công; đủ/thiếu tiền, vật phẩm và chỗ chứa không làm mất dữ liệu; mọi UI phản ánh một trạng thái.',image='05-trading.png')
feature('Bản đồ camera va chạm và chuyển vùng','Đã có hai scene build và cần kiểm tra tích hợp',
 'Build Settings bật Assets/Vung1.unity và Assets/Vung2.unity. Còn Assets/Scenes/Vung2.unity không nằm trong danh sách build này. Vung1 có Grid, Farm Landscape, ba Area, trigger camera, Vung2Teleport, NPC, BGM và FarmSystem.',
 [('MapTransition','private void TrackPlayer'),('CinemachineTargetSetup','private void Start'),('SceneTransition','private void LoadTargetScene'),('SceneSpawnManager','private void Start'),('WorldDepthSorting','private void UpdateOrder'),('Vung1FarmDesigner',None)],
 'Cinemachine 3.1.7 với CinemachineCamera và Confiner2D; Physics2D collider; Tilemap; SceneManager; SortingGroup.',
 'MapTransition tăng Priority=20 khi Player trong trigger, về 0 khi ra. Camera tìm Player theo tag. SceneTransition dùng tên targetScene để LoadScene, SceneSpawnManager đặt player tại spawnPoint; WorldDepthSorting tính thứ tự theo chân.',
 'Scene trùng tên dễ chọn nhầm. Trigger isTransitioning chưa có khôi phục khi tên scene sai hoặc load ném lỗi. Bản đồ ao, kho, nhà, rừng và quầy hàng là cảnh quan; không chứng minh có câu cá, mở rương, vào nhà hay khai thác. Chưa chạy lại hành trình chuyển vùng toàn diện trong lần này.',
 ['Chốt scene chuẩn trong Build Settings, dùng đường dẫn hoặc định danh scene rõ ràng.','Kiểm tra trigger hai chiều, spawn point, camera và UI persistent với player hiện có.','Tách vật trang trí và đối tượng có tương tác; chỉ thêm script khi có đặc tả chức năng.'],
 'Đi qua mọi lối nối không kẹt collider; Vung1 ↔ Vung2 không nhân bản Player/clock/HUD; spawn và camera đúng; báo lỗi scene không hợp lệ rõ ràng.')
feature('Tồn tại qua scene và lưu tải game','Chỉ có persistence trong phiên và DTO từng phần',
 'PlayerPersistence, UIManager và FarmInventoryPresentation dùng singleton/DontDestroyOnLoad; FarmGameTime bootstrap persistent. TradeProgress.Capture/Restore và FarmGameTime.ExportState/ImportState cung cấp DTO. Chưa tìm thấy file save, PlayerPrefs hoặc serializer save tổng hợp trong gameplay khảo sát.',
 [('PlayerPersistence','DontDestroyOnLoad'),('UIManager','DontDestroyOnLoad'),('TradeProgress','public List<TradeUsageRecord> Capture'),('FarmGameTime','public GameTimeState ExportState')],
 'DontDestroyOnLoad, Resources và SceneManager của Unity. Chưa có package save được tích hợp vào gameplay; có thể dùng JsonUtility tích hợp nếu chọn JSON.',
 'Object tồn tại khi đổi scene giữ dữ liệu trong RAM cho phiên hiện tại. Khi thoát game các object đó bị hủy; DTO chưa được ghi xuống đĩa.',
 'Chưa có New Game, Continue, save slot, version/migration, recovery hay trạng thái ruộng theo scene. Cây và đất thuộc scene không được DontDestroyOnLoad cùng Player. Persistence không giải quyết trùng PlayerCurrency trên cùng Player.',
 ['Thiết kế SaveGame có version, sceneId/spawn, player, itemID/quantity/slot, money, time, tradeUsage, soil và cropStates.','Tạo bộ tra ID → asset, validate trước khi thay đổi state, ghi file tạm rồi thay thế an toàn.','Nạp clock/ruộng/túi/tiền cùng một giao dịch phục hồi; thêm save/load UI và backup.','Kiểm thử đóng hẳn game, file lỗi, bản save cũ, scene thay đổi và restore dữ liệu từng phần thất bại.'],
 'Thoát tiến trình rồi mở lại phục hồi chính xác đồ, tiền, ngày giờ, vị trí, đất, cây và lượt giao dịch; save lỗi không làm mất phiên hợp lệ.')
feature('Công cụ Editor và bảo đảm chất lượng','Có công cụ nội bộ và cần tách khỏi bản phát hành',
 '11 script Editor tạo map, UI, Animator, preview, clock, lịch, trading và test setup; 2 script Unity Test Framework và 3 component test thủ công trong Assets/Script/Tests. FarmTestSetup thêm 11 nông sản ×10 vào prefab/scene; CurrencyTest dùng F2/F3 tiền, F4 +20 phút, F5 +1 ngày; SellItemTest dùng F6.',
 [('FarmTestSetup','public static void Configure'),('CurrencyTest','private void Update'),('SellItemTest','private void SellFirstItem'),('TradingChecks',None),('FarmTimeChecks',None),('FarmActionPlayModeChecks',None),('GameDateTests',None),('TradingTransactionTests',None)],
 'UnityEditor APIs; Unity Test Framework 1.6.0; Unity MCP v10.3.0 phục vụ kiểm tra/điều khiển Editor, không phải gameplay.',
 'Builder dựng asset/scene khi gọi menu. Test tự động EditMode kiểm lịch và atomic transaction; FarmTimeChecks chạy trực tiếp trong Play. Component test thủ công còn nằm trong gameplay assembly.',
 'Runtime hiện có CurrencyTest và ItemPriceTest. CurrencyTest không bọc UNITY_EDITOR/DEVELOPMENT_BUILD nên phím tiền/thời gian có thể vào bản phát hành. README cấu trúc script ghi phím cũ F1/F2 và F3, trái code hiện tại. SellItemTest không dùng TradingService và chưa bảo đảm tràn số/commit nguyên tử như giao dịch mới.',
 ['Tắt hoặc bọc mã debug cho build phát hành; cập nhật README theo phím F2–F6 thật.','Thêm kiểm thử deserialize prefab, đúng một ví và đường đưa công cụ vào hotbar.','Đóng gói kiểm tra PlayMode và build smoke test; kiểm tra cảnh báo, profiler, âm thanh và độ phân giải mục tiêu.','Chỉ chạy builder khi chủ động dựng lại vì có thể ghi đè bố cục/clip đã chỉnh tay.'],
 'Bản release không cộng tiền/tua ngày qua phím debug; kiểm thử dùng scene khởi đầu thật và phát hiện được hai lỗi cấu hình hiện tại.')

doc=Document();sec=doc.sections[0]
sec.page_width=Cm(21);sec.page_height=Cm(29.7)
sec.top_margin=Cm(1.65);sec.bottom_margin=Cm(1.6);sec.left_margin=Cm(1.8);sec.right_margin=Cm(1.8)
for name in ['Normal','Title','Subtitle','Heading 1','Heading 2','Heading 3']:
    st=doc.styles[name];st.font.name='Arial';st.font.color.rgb=RGBColor(0,0,0)
    st.font.size=Pt(10.5 if name=='Normal' else 25 if name=='Title' else 17 if name=='Heading 1' else 12)
    st.paragraph_format.space_after=Pt(6)
doc.styles['Normal'].paragraph_format.line_spacing=1.12
doc.styles['Heading 1'].paragraph_format.space_before=Pt(12)
doc.styles['Heading 2'].paragraph_format.space_before=Pt(9)
header=sec.header.paragraphs[0];header.text='FARMGAME   |   BÁO CÁO KHẢO SÁT CHỨC NĂNG';header.style='Normal'
header.runs[0].font.size=Pt(8)
footer=sec.footer.paragraphs[0];footer.alignment=2
footer.add_run('Khảo sát 03 11 2026   •   Trang ')
field=OxmlElement('w:fldSimple');field.set(qn('w:instr'),'PAGE');footer._p.append(field)
def para(text,bold=None):
    p=doc.add_paragraph()
    if bold:p.add_run(bold+' ').bold=True
    p.add_run(text);return p
def heading(t,l=1):doc.add_heading(t,l)
def bullets(seq):
    for text in seq:doc.add_paragraph(text,'List Bullet')
def table(headers,rows,widths=None):
    t=doc.add_table(rows=1,cols=len(headers));t.autofit=False
    if widths:
        for c,w in zip(t.columns,widths):c.width=Cm(w)
    for i,v in enumerate(headers):t.rows[0].cells[i].text=str(v)
    for row in rows:
        cells=t.add_row().cells
        for c,v in zip(cells,row):c.text=str(v)
    for ri,row in enumerate(t.rows):
        pr=row._tr.get_or_add_trPr()
        if ri==0:
            rep=OxmlElement('w:tblHeader');pr.append(rep)
        for ci,c in enumerate(row.cells):
            if widths:c.width=Cm(widths[ci])
            tcpr=c._tc.get_or_add_tcPr(); mar=OxmlElement('w:tcMar')
            for side in ['top','left','bottom','right']:
                v=OxmlElement('w:'+side);v.set(qn('w:w'),'90');v.set(qn('w:type'),'dxa');mar.append(v)
            tcpr.append(mar)
            borders=OxmlElement('w:tcBorders')
            for side in ['top','left','bottom','right']:
                b=OxmlElement('w:'+side);b.set(qn('w:val'),'single');b.set(qn('w:sz'),'4');b.set(qn('w:color'),'D9D9D9');borders.append(b)
            tcpr.append(borders)
            shade=OxmlElement('w:shd');shade.set(qn('w:fill'),'DDE8EE' if ri==0 else ('F5F7F8' if ri%2==0 else 'FFFFFF'));tcpr.append(shade)
            for p in c.paragraphs:
                p.paragraph_format.space_after=Pt(2);p.paragraph_format.line_spacing=1.05
                for r in p.runs:r.font.size=Pt(9);r.bold=ri==0
    return t
def picture(path,caption):
    p=doc.add_paragraph();p.paragraph_format.keep_with_next=True
    p.add_run().add_picture(str(path),width=Cm(17.2))
    p=para(caption);p.paragraph_format.space_after=Pt(9)
    for r in p.runs:r.font.size=Pt(9)

doc.add_paragraph('Báo cáo chức năng trò chơi FarmGame','Title')
doc.add_paragraph('Dữ liệu   •   Mã nguồn   •   Package Unity   •   Lộ trình hoàn thiện','Subtitle')
para('Ngày khảo sát 03/11/2026     Unity 6000.3.24f1')
para('Dự án đã có phần lớn vòng lặp nông trại cơ bản: di chuyển, ruộng, gieo và thu hoạch, túi đồ, NPC, giao dịch và lịch ngày đêm. Tuy nhiên, chưa thể xem là trò chơi hoàn chỉnh: giao dịch từ scene thật đang bị dữ liệu ô trống chặn, Player có hai ví, hotbar chưa có đường đổi vật phẩm từ các ô sau và chưa có save/load lâu dài.')
para('Báo cáo dành cho người phát triển và người nghiệm thu. Mỗi nhóm chức năng nêu dữ liệu, script liên quan, thành phần Unity đang dùng, luồng thực hiện, phần thiếu, bước hoàn thiện và tiêu chí kiểm tra. Đây là khảo sát trạng thái hiện tại; không sửa mã gameplay, prefab hoặc scene để che các vấn đề phát hiện.')
heading('Phạm vi và cách đọc',2)
bullets(['Đã đọc 68 script dự án với 5.821 dòng tại Assets/Script, Assets/Editor và Assets/Tests; đối chiếu asset dữ liệu, prefab, scene YAML, manifest, package lock và tài liệu Docs. Không coi script ví dụ TextMesh Pro là tính năng riêng của game.','Đã chạy Unity EditMode và kiểm tra clock trong Play Mode; chụp mới sáu ảnh Game View 861 × 495. Mở panel bằng API runtime để ghi hình, không coi ảnh là bằng chứng thao tác chuột/bàn phím trọn luồng.','Đã triển khai lõi nghĩa là có logic và tích hợp nhìn thấy được; không đồng nghĩa sẵn sàng phát hành. Chưa triển khai nghĩa là không tìm thấy bằng chứng mã/dữ liệu thực hiện trong phạm vi kiểm tra.','Đường dẫn kèm số dòng trỏ về snapshot mã hiện tại. Mọi số lượng và phiên bản phản ánh dữ liệu cục bộ ngày khảo sát, không phải gợi ý phiên bản mới nhất.'])
heading('Các mục trong báo cáo',2)
for t in ['Tổng hợp tình trạng chức năng','Các vấn đề cần xử lý trước','Chi tiết 18 nhóm chức năng','Danh mục dữ liệu hiện có','Package và module Unity','Minh chứng trực tiếp trong game','Lộ trình nghiệm thu','Phụ lục toàn bộ script và nguồn đối chiếu']:para(t)

doc.add_page_break();heading('Tổng hợp tình trạng chức năng')
table(['Mã','Nhóm chức năng','Tình trạng'],[(f'F{i:02}',f['title'],f['status']) for i,f in enumerate(features,1)],[1.1,8.6,7.7])
heading('Kết quả kiểm tra mới',2)
para('Unity Test Runner EditMode đạt 25/25, 0 failed, 0 skipped; gồm 24 test GameDate và 1 test TradingTransactionTests.AtomicTradeRegressionSuite chứa 23 kiểm tra giao dịch. Job 211555fc3fa64ac0ad84146660d1ed18. FarmTimeChecks.Run thực thi thành công trong Play Mode và ghi PASS 30 checks vào Docs/Time/calendar-validation.txt.')
para('Console truy vấn sau kiểm tra không có error hoặc warning tại thời điểm lấy mẫu. Điều đó không phủ nhận các lỗi cấu hình được phát hiện qua trạng thái UI và dữ liệu runtime. Chưa build player, chưa chạy lại bộ 61 kiểm tra animation, chưa kiểm thử save ra đĩa hoặc mọi tỷ lệ màn hình.')

heading('Các vấn đề cần xử lý trước')
issues=[('P0','Giao dịch bị chặn bởi ô trống','Inventory.InitializeInventory; CaptureTradeSnapshot; TradingService.Plan','Chuẩn hóa ô trống và test đúng prefab deserialize.'),('P0','Hai PlayerCurrency trên một Player','Scene Vung1 và Player prefab; runtime 50.000 và 500','Giữ một ví và nối mọi consumer vào cùng nguồn.'),('P1','Công cụ và hạt khó tiếp cận hotbar','Hotbar chỉ sáu ô đầu; túi khởi tạo 11 nông sản','Thêm đổi vị trí/gán nhanh và thử vòng lặp từ game mới.'),('P1','Chưa lưu game và ruộng lâu dài','DTO clock/trade chỉ ở RAM; cây thuộc scene','Save tổng hợp và snapshot ruộng theo scene.'),('P1','BeetrootSeed trỏ prefab nông sản','Assets/Data/Item/BeetrootSeed.asset','Trỏ đúng BeetrootSeedCollectable và test thả/nhặt.'),('P1','Khóa hội thoại chưa đồng bộ','PlayerMovement.Update; InventoryUI.SetOpen','Thống nhất quy tắc input và mở panel.'),('P2','Giá và mô tả không khớp gameplay','ItemData, TradeOffer, stageDuration','Chốt nguồn giá và thời gian trồng thực tế.'),('P2','Phím debug có thể vào release','CurrencyTest.Update; FarmTestSetup','Tách cấu hình dev và release, cập nhật hướng dẫn.')]
table(['Mức','Vấn đề','Vị trí','Hướng xử lý'],issues,[.9,4.3,6.4,5.8])
para('P0 là vấn đề chặn hoặc làm sai luồng kinh tế hiện tại; P1 là thiếu tích hợp cốt lõi; P2 là hoàn thiện và chất lượng. Các mục này là đề xuất ưu tiên, không phải độ nghiêm trọng theo một chuẩn ngoài dự án.')

for i,f in enumerate(features,1):
    doc.add_page_break();heading(f'F{i:02}  '+f['title'])
    para(f['status'],bold='Tình trạng')
    heading('Thành phần dữ liệu',2);para(f['data'])
    heading('Code sử dụng và luồng xử lý',2)
    for name,method in f['code']:para(ref(name,method))
    para(f['flow'])
    heading('Thành phần Unity và plugin',2);para(f['plugins'])
    heading('Phần chưa hoàn thiện',2);para(f['gaps'])
    heading('Các bước hoàn thiện',2)
    for n,s in enumerate(f['steps'],1):para(f'{n}. {s}')
    para(f['accept'],bold='Tiêu chí nghiệm thu')
    if f['image']:para('Ảnh đối chiếu '+f['image']+' tại phần Minh chứng trực tiếp trong game.')

doc.add_page_break();heading('Danh mục dữ liệu hiện có')
para('Các bảng dưới lấy trực tiếp từ asset trong Assets/Data. Mua và bán ở đây là ItemData; giá TradeOffer có bảng riêng. Giá 0 chỉ có nghĩa giá trị cấu hình bằng 0, không tự suy ra vật phẩm miễn phí trong UI.')
table(['Asset','ID','Loại','Stack','Mua','Bán','Prefab'],[(Path(p).stem,d['itemID'],['Resource','Tool','Seed'][d['itemCategory']],d['maxStack'],d['buyPrice'],d['sellPrice'],Path(guids.get(d.get('collectablePrefab',{}).get('guid',''),'')).name or 'Chưa gán') for p,d in sorted(items)],[2.3,2.6,1.9,1,1.1,1.1,6.4])
para('Đặc biệt: BeetrootSeed dùng cùng GUID c0cf47222cacdff4c9a5789029a7baa4 với prefab nông sản củ dền. Prefab hạt riêng Assets/Prefabs/Collectables/BeetrootSeedCollectable.prefab đã tồn tại nhưng chưa được ItemData này sử dụng.')
heading('Cây trồng',2)
table(['Asset','Hạt','Thu hoạch','Mỗi stage','Số lượng','Chờ chín'],[(Path(p).stem,Path(guids.get(d['seedItem']['guid'],'')).stem,Path(guids.get(d['harvestItem']['guid'],'')).stem,str(d['stageDuration'])+' giây',d['harvestAmount'],d.get('matureDropDelay',0)) for p,d in crops],[3.4,3.1,3.1,2.7,2.1,3])
para('Mỗi CropData có sáu sprite giai đoạn. Với stage 0 ban đầu và năm lần chuyển stage, 3 giây/stage tương ứng 15 giây tăng trưởng đến stage 5 khi hệ số bằng 1. Ban đêm hệ số 1,2; mùa hiện chưa ảnh hưởng tốc độ hoặc khả năng gieo.')
heading('Công thức NPC',2)
def ingredient(entries):return ' + '.join(f"{Path(guids.get(e['item']['guid'],'')).stem} ×{e['quantity']}" for e in entries) or 'Không'
table(['Offer ID','Đầu vào vật phẩm','Tiền trả','Đầu ra vật phẩm','Tiền nhận'],[(d['id'],ingredient(d['inputs']),d['moneyCost'],ingredient(d['outputs']),d['moneyReward']) for p,d in sorted(offers)],[2.8,4.8,1.8,5.9,2.1])
para('Cả năm offer đang active=1 và useLimit=0 tức không giới hạn. FarmerDialogue có 5 dòng và lựa chọn mở giao dịch ở dòng đầu. Giá công thức hiện độc lập với BuyPrice/SellPrice nên cần quyết định chủ ý thiết kế trước khi cân bằng kinh tế.')

heading('Schema dữ liệu cần lưu và trạng thái triển khai',2)
table(['Dữ liệu','Đã có','Phần phải bổ sung'],[('Vật phẩm','ItemData và ItemStack runtime','DTO itemID, quantity, slotIndex; catalog resolve ID'),('Tiền','PlayerCurrency.money','Một ví duy nhất và trường money trong save'),('Thời gian','GameTimeState Export/Import','Ghi file và phục hồi cùng cây/đất'),('Giao dịch','TradeUsageRecord Capture/Restore','Lưu danh sách và ID ổn định'),('Cây','CropPlant runtime và dictionary cell','sceneId, cropId, cell, stage, progress'),('Đất','Tilemap và coroutine timer','sceneId, cell, trạng thái và timer còn lại'),('Player','Transform và Facing runtime','Scene, spawn/vị trí, hướng và chỉ số nếu bổ sung'),('Thiết lập','Chưa có UI setting tổng hợp','Âm lượng, phím, độ phân giải, ngôn ngữ nếu cần')],[3,5.2,9.2])

doc.add_page_break();heading('Package và module Unity')
para('Nguồn xác nhận là Packages/manifest.json và Packages/packages-lock.json. Bảng phân biệt bằng chứng dùng trong mã/scene với việc chỉ được cài. Package cài sẵn không đồng nghĩa tính năng đã hoàn thành. Không cài hoặc nâng cấp package trong đợt khảo sát này.')
manifest=json.loads((ROOT/'Packages/manifest.json').read_text())['dependencies'];lock=json.loads((ROOT/'Packages/packages-lock.json').read_text())['dependencies']
used={'com.coplaydev.unity-mcp':'Đang dùng khảo sát Editor và chụp Game View; không phải gameplay.','com.unity.cinemachine':'Có using Unity.Cinemachine, CinemachineCamera và camera vùng.','com.unity.feature.2d':'Bộ package 2D; game dùng sprite/tilemap. Không suy ra tất cả công cụ con đều được dùng.','com.unity.inputsystem':'Có Keyboard.current, Mouse.current, InputAction và UI module.','com.unity.test-framework':'Đã chạy 25 EditMode test trong lần khảo sát.','com.unity.ugui':'Canvas, Button, Image, ScrollRect và TMPro trong UI.','com.unity.services.economy':'Đã cài; chưa tìm thấy gọi Services Economy trong gameplay. Ví và trade dùng C# tự viết.','com.unity.multiplayer.center':'Đã cài công cụ; chưa có luồng multiplayer/network trong script game.','com.unity.visualscripting':'Đã cài; chưa thấy bằng chứng luồng gameplay dùng graph trong phạm vi khảo sát.','com.unity.timeline':'Đã cài; chưa có bằng chứng gameplay điều khiển cutscene Timeline.','com.unity.pipeline':'Có EditorPipelineManager.asset; chưa thấy gameplay gọi pipeline.','com.unity.collab-proxy':'Công cụ quản lý phiên bản; không chứng minh cơ chế gameplay.','com.unity.ide.rider':'Tích hợp IDE; không phải plugin gameplay.','com.unity.ide.visualstudio':'Tích hợp IDE; không phải plugin gameplay.'}
rows=[]
for k,v in manifest.items():
    if '.modules.' not in k:rows.append((k,'v10.3.0 (Git)' if k=='com.coplaydev.unity-mcp' else v,used.get(k,'Đã khai báo; chưa xác minh sử dụng.')))
table(['Package','Phiên bản cục bộ','Bằng chứng và mức dùng'],rows,[6.1,3.1,8.2])
heading('Các package 2D và phụ thuộc nổi bật trong lock',2)
table(['Package','Phiên bản','Vai trò quan sát'],[(k,d['version'],'Sprite/Tilemap thuộc pipeline asset; không mặc định mọi tính năng được dùng') for k,d in lock.items() if k.startswith('com.unity.2d.')],[6.3,2.8,8.3])
heading('Các module tích hợp được khai báo',2)
mods=[(k.replace('com.unity.modules.',''),v) for k,v in manifest.items() if '.modules.' in k]
para('Manifest khai báo '+str(len(mods))+' module tích hợp. Đây là thành phần engine, không phải '+str(len(mods))+' chức năng gameplay riêng. Các module có bằng chứng trực tiếp gồm animation, audio, physics2d, tilemap, ui, imageconversion và screencapture. AI, terrain, cloth, vehicles, VR và XR có trong manifest nhưng chưa thấy gameplay tương ứng.')
table(['Module','Version','Module','Version'],[(mods[i][0],mods[i][1],mods[i+1][0] if i+1<len(mods) else '',mods[i+1][1] if i+1<len(mods) else '') for i in range(0,len(mods),2)],[6,2.7,6,2.7])

doc.add_page_break();heading('Minh chứng trực tiếp trong game')
para('Các ảnh sau được chụp mới từ Game View của Unity đang chạy FarmGame ngày 03/11/2026 ở 861 × 495. Mũi tên và số là lớp chỉ dẫn báo cáo; không tạo thêm đối tượng game. Ảnh gốc giữ tại Docs/Audit20261103. Các panel được mở bằng API runtime để đối chiếu trực quan, không phải kết quả kiểm thử thao tác input từ đầu đến cuối.')
shots=[('01-game.png',[('Đồng hồ và lịch ngày mùa',175,38),('Số tiền HUD đang hiển thị 500 xu',778,18),('Sáu ô đầu của túi dùng làm hotbar',438,463)],'Hình 1  Trạng thái Play Mode khởi đầu với hotbar và HUD'),('02-inventory.png',[('11 stack nông sản khởi tạo',329,220),('Ô thứ 12 hiển thị trống nhưng ItemStack tồn tại',505,255),('Bảng thông tin vật phẩm theo focus',627,235)],'Hình 2  Túi đồ thực tế và ô trống gây khác biệt với test cô lập'),('03-calendar.png',[('Tháng và năm đang xem',433,86),('Ngày 01 nằm đúng cột Chủ Nhật',582,173),('Điều hướng tháng và trở về hôm nay',432,403)],'Hình 3  Lịch 42 ô dùng chung nguồn FarmGameTime'),('04-dialogue.png',[('Hộp hội thoại của NPC',429,338)],'Hình 4  Hộp hội thoại được mở với FarmerDialogue trong Play Mode'),('05-trading.png',[('Công thức mua hạt 50 xu',292,167),('Thông báo Inventory có dữ liệu không hợp lệ',552,299),('12 ô đọc từ túi hiện tại',427,368)],'Hình 5  Bằng chứng lỗi tích hợp giao dịch ngay trong scene thật'),('06-crops.png',[('Khu ruộng có cây trưởng thành',402,267)],'Hình 6  Cảnh ruộng trong phiên Play Mode tại thời điểm khảo sát')]
for filename,notes,caption in shots:
    path=annotated(filename,notes);picture(path,caption)
    if filename=='05-trading.png':para('Đối chiếu runtime: ô index 11 là ItemStack có item=NULL và quantity=0. TradingService.Plan kiểm s!=null rồi từ chối item==null; mọi offer bị chặn trước khi xét đủ tiền. Ảnh này không được thay bằng ảnh giao dịch thành công cũ để tránh che tình trạng hiện tại.')
    if filename in ['02-inventory.png','04-dialogue.png','06-crops.png']:doc.add_page_break()

heading('Các chức năng chưa có bằng chứng triển khai')
para('Những mục dưới là khoảng trống xác định từ code và dữ liệu, không phải yêu cầu tự động phải bổ sung vào game. Cần chốt phạm vi sản phẩm trước khi triển khai.')
table(['Nhóm','Bằng chứng hiện có','Phần còn thiếu'],[('Tưới nước, rìu, cuốc chim, câu cá','Có enum ToolType và một số sprite dụng cụ','Luật tương tác, ItemData/prefab, animation, dữ liệu mục tiêu và test'),('Chăn nuôi, nấu ăn, chế tạo, mật ong','Một số description nông sản nhắc đến','Manager, recipe, dữ liệu động vật/công trình và UI'),('Nhiệm vụ, quan hệ, lịch NPC','Có hội thoại và NPC wander','Quest state, điều kiện, reward, friendship và lưu tiến độ'),('Thời tiết và tác động mùa','Có SeasonType và SeasonChanged','Weather data, visual, luật tác động cây và bản đồ'),('Rương, kho, vào nhà, khai thác','Có cảnh trang trí nhà, thùng, cây, đá','Component tương tác, container/scene nội thất và luật tài nguyên'),('Menu và thiết lập sản phẩm','Game bắt đầu từ scene build','New Game, Continue, pause menu, settings và hướng dẫn'),('Multiplayer và cloud economy','Có package công cụ/dịch vụ trong manifest','Luồng kết nối, authority, account và gọi backend'),('Phát hành','Có scene build settings và test Editor','Player build, test thiết bị, hiệu năng và kiểm tra release')],[4.3,5.5,7.6])

doc.add_page_break();heading('Lộ trình hoàn thiện và nghiệm thu')
table(['Đợt','Công việc','Điều kiện kết thúc'],[('1  Sửa tích hợp','Chuẩn hóa ô trống; bỏ ví trùng; sửa prefab hạt; khóa UI đồng bộ','Từ Vung1 mặc định mua và bán thành công; một nguồn tiền; nhặt/thả đúng item'),('2  Hoàn chỉnh vòng lặp','Cho đổi/gán hotbar; cân bằng giá và tăng trưởng; dọn CropPlant dư','Người chơi tự lấy cuốc, gieo hạt, chờ, thu hoạch, bán và mua lại hạt bằng UI'),('3  Lưu tiến độ','Save tổng hợp, state ruộng theo scene, restore và recovery','Đổi vùng và khởi động lại giữ nguyên trạng thái; file lỗi được xử lý an toàn'),('4  Mở rộng có chọn lọc','Chọn các chức năng tưới, công cụ, quest, thời tiết và công trình theo ưu tiên','Mỗi chức năng có dữ liệu, input, UI, save và tiêu chí riêng'),('5  Chuẩn bị phát hành','Tách debug, cập nhật hướng dẫn, menu/setting, build và test mục tiêu','Không có phím cheat release; bản build chơi trọn vòng lặp, đúng layout và âm thanh')],[2.5,8.3,6.6])
heading('Kịch bản nghiệm thu tối thiểu',2)
bullets(['Mở Vung1 từ trạng thái mới, kiểm đúng một Player, một Inventory, một PlayerCurrency, một clock và một HUD điều khiển.','Dùng input thật để đưa cuốc/hạt vào hotbar, cuốc rồi gieo; kiểm không trừ trước impact, không nhân bản khi nhấp nhanh hoặc hủy.','Chờ cây chín; với túi đầy phải giữ cây; khi có chỗ nhận đúng số lượng.','Đến NPC nhấn E, chọn giao dịch; mua hạt, bán cà rốt, đổi vật phẩm và đổi hỗn hợp; kiểm tiền/túi/lượt cùng thay đổi.','Mở và đóng mọi cửa sổ theo thứ tự khác nhau; kiểm input thế giới, cursor và NPC được khóa/giải phóng đúng.','Đổi Vung1 → Vung2 → Vung1; kiểm camera/spawn và ruộng. Thoát hẳn rồi load khi hệ thống lưu đã được xây dựng.','Chạy 25 EditMode, 30 kiểm tra clock và bộ kiểm tra animation trong phiên mới; thêm test scene prefab thật để ngăn tái phát lỗi hiện tại.','Build release cho nền tảng mục tiêu và chơi trọn chu trình; kiểm phím debug, nhiều tỷ lệ, âm lượng và log lỗi.'])

doc.add_page_break();heading('Phụ lục toàn bộ script dự án')
para('Danh mục gồm toàn bộ 68 script tự viết trong ba thư mục đã khảo sát. Số dòng giúp nhận diện phiên bản đọc; danh sách không bao gồm script của package hoặc ví dụ TextMesh Pro. Mã gameplay được trình bày ở các mục F01–F18; phụ lục này bảo đảm các helper và công cụ không bị bỏ sót.')
for base,label in [('Assets/Script','Gameplay và component test thủ công'),('Assets/Editor','Công cụ và kiểm tra Editor'),('Assets/Tests','Unity Test Framework')]:
    heading(label,2)
    table(['Script','Dòng','API hoặc trách nhiệm nhận diện'],[(p.replace(base+'/',''),len(s.splitlines()),', '.join(dict.fromkeys(re.findall(r'public\s+(?:static\s+)?(?:[\w<>\[\],.?]+\s+)+(\w+)\s*\(',s)))[:190] or 'Enum, dữ liệu hoặc vòng đời Unity') for p,s in sorted(sources.items()) if p.startswith(base+'/')],[7.4,1.2,8.8])
heading('Kiểm tra scene và liên kết script',2)
scene_rows=[]
for p in [ROOT/'Assets/Vung1.unity',ROOT/'Assets/Vung2.unity',ROOT/'Assets/Scenes/Vung2.unity']:
    if p.exists():
        txt=p.read_text(encoding='utf-8-sig');refs=re.findall(r'm_Script: \{fileID: 11500000, guid: (\w+)',txt)
        counts=Counter(guids.get(g,g) for g in refs)
        scene_rows.append((p.relative_to(ROOT).as_posix(),'Có' if p.parent==ROOT/'Assets' else 'Không',len(refs),'; '.join(f'{Path(k).stem} ×{v}' for k,v in counts.items() if k.startswith('Assets/Script'))))
table(['Scene','Build','Script refs','Component tự viết ghi trong YAML'],scene_rows,[4,1.2,1.6,10.6])
para('Các instance prefab và override có thể khiến số component runtime khác số m_Script ghi trực tiếp trong scene YAML; không dùng bảng này để thay thế đếm runtime. Ví dụ hai PlayerCurrency trên cùng Player đã được kiểm tra trực tiếp trong Play Mode. Chưa tuyên bố mọi GUID package đều được xác thực vì chúng có thể nằm trong PackageCache.')
heading('Nguồn đối chiếu và giới hạn',2)
bullets(['Nguồn chính: Assets/Script, Assets/Editor, Assets/Tests; Assets/Data/Item, Crop, Trading; Assets/Prefabs/Player.prefab; Assets/Resources/FarmTimeSystem.prefab; ba file scene được liệt kê.','Cấu hình: ProjectSettings/ProjectVersion.txt; EditorBuildSettings.asset; ProjectSettings.asset activeInputHandler=1; Packages/manifest.json và packages-lock.json.','Tài liệu trước đây: Docs/PlayerActions/README.md và validation.txt; Docs/Trading/README.md; Docs/Time/GameCalendar.md, calendar-validation.txt, scene-validation.txt; Docs/UI/README.md; Docs/Vung1/README.md. Tài liệu cũ là tham khảo lịch sử, ưu tiên code/runtime hiện tại khi mâu thuẫn.','Ảnh mới: Docs/Audit20261103/01-game.png đến 06-crops.png. Ảnh ruộng dùng dịch chuyển Player và đặt clock 12:00 trong RAM để thấy rõ cảnh; các thay đổi runtime kết thúc khi dừng Play. Panel dialogue/trading được mở trực tiếp bằng API, chưa kiểm tra lại khoảng cách E bằng thao tác vật lý.','Không chạy các menu dựng lại map/UI/Animator để tránh ghi đè nội dung hiện tại. Không sửa script/prefab/scene game. Unity đã trở lại Edit Mode với Assets/Vung1.unity và scene dirty=False.','Độ hoàn thiện nêu theo bằng chứng khảo sát, không dùng phần trăm tùy ý. Không có yêu cầu sản phẩm gốc đầy đủ nên danh sách chưa triển khai chỉ là hiện trạng và gợi ý phạm vi.'])
doc.core_properties.title='Báo cáo chức năng trò chơi FarmGame'
doc.core_properties.subject='Dữ liệu mã nguồn package Unity và lộ trình hoàn thiện'
doc.core_properties.author='Báo cáo khảo sát dự án'
for st in doc.styles:
    for border in st.element.findall('.//'+qn('w:pBdr')):
        border.getparent().remove(border)
for p in doc.paragraphs:
    for border in p._p.findall('.//'+qn('w:pBdr')):
        border.getparent().remove(border)
for t in doc.tables:
    for row in t.rows:
        for c in row.cells:c.vertical_alignment=WD_CELL_VERTICAL_ALIGNMENT.CENTER
doc.save(DOC)
inventory={'scripts':[{ 'path':p,'lines':len(s.splitlines()),'sha256':hashlib.sha256(s.encode()).hexdigest()} for p,s in sorted(sources.items())],'features':[f['title'] for f in features],'sceneSummary':scene_rows,'testJob':'211555fc3fa64ac0ad84146660d1ed18'}
(OUT/'audit_inventory.json').write_text(json.dumps(inventory,ensure_ascii=False,indent=2),encoding='utf-8')
print(str(DOC));print('features',len(features),'scripts',len(sources),'paragraphs',len(doc.paragraphs),'tables',len(doc.tables))
