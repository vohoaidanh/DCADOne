# Rà soát thiết kế harness và lõi Schematic, trước khi viết code harness

Ngày 2026-12-26. Yêu cầu của chủ dự án: đánh giá toàn diện từ chức năng, kiến trúc đến thứ tự thực hiện, theo mục tiêu *hiệu quả cao, nhẹ, linh hoạt
qua addon, đơn giản, nhìn thấy và tác động*. Trả lời của chủ dự án cùng ngày: *"Không có tài liệu thực nào chuẩn cả. Hãy tự tìm 1 sơ đồ điện máy móc off
highway nào đó phổ biến và làm. Bạn hãy lập kế hoạch sửa và sửa lại kế hoạch, sửa design doc"*. Kế hoạch sửa và chỗ đã sửa: mục 7. Xong hết thì tệp này
chuyển sang `done/`.

Đã xem: toàn bộ `docs/harness/`, ADR 0007, 0013, 0014, 0016, 0023, 0024, CR-49, CR-54, tài liệu harness cũ, và code của Core, Engine, Sdk, App, hai module.
Đã thử: mockup với máy demo, rồi với một **máy cỡ thật** nạp tạm vào trang (controller 66 dây trên một giắc, 14 van, 10 cảm biến, 8 công tắc, màn
hình, cần điều khiển: 36 đầu, 88 dây trong một bó); đo app bản Release.

## 1. Kết luận

Nền tốt và đúng hướng: một mô hình duy nhất, dây nối chân thật chứ không suy từ hình vẽ, mọi thay đổi là một bước hoàn tác, thiết kế đã chia bước có bài
thử. **Chưa nên viết code harness ngay**: thiết kế mới chạy đúng với máy nhỏ, còn ba chỗ có thể làm cắt sai dây, và vài việc đã rơi khỏi kế hoạch.

| Mục tiêu | Hiện nay | Chỗ hở lớn nhất |
|---|---|---|
| Hiệu quả cao | *Generate*, *Next*, điền cos hàng loạt đều đúng ý | Máy cỡ thật: không tự ra bó, bản in không đọc được (R-04…R-07) |
| Nhẹ | Mở app 2,4 giây, khoảng 150 MB bộ nhớ riêng; mở dự án 3 000 thiết bị 1 giây, một lần sửa 0,02 đến 0,04 giây | Không có; còn giảm được giờ mở app (R-25) |
| Nhìn thấy và tác động | Mặt giắc, cọc, mặt cắt bó: bấm vào là sửa | **Dây** chưa chọn được như một vật (R-08) |
| Linh hoạt, addon | Thư viện công ty đã rất tốt | Muốn cài addon phải build lại dcad; bảng và loại vật tư ghi cứng (R-18, R-20) |
| Kiến trúc | Lõi vững, ranh giới giữa các phần có bài thử canh giữ | App chưa chuyển được giữa hai trang làm việc (R-12) |
| Thứ tự làm | Bước nhỏ, có phiếu, có bài thử | Bảng cắt đầu tiên ở bước 22 trên 26 (mục 4) |

## 2. Phát hiện

**P0** = sửa thiết kế trước khi viết code; **P1** = sửa ở bước có liên quan; **P2** = nên làm.

### Dây bị cắt sai chiều dài

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-01 | P0 | Dây đi vào tủ mà chưa nhập đoạn trong tủ thì bảng cắt vẫn in số như đã đủ. Mockup, W1: dây 4 từ X1 vào F1 in `1100`, không dấu gì, *To do* không nhắc | Chưa nhập thì in `1100 + A30 ?`, nằm trong *To do* và NOT FOR PRODUCTION. Mỗi tủ có một số mặc định, nhập một lần cho mọi dây đi vào |
| R-02 | P0 | `LengthOverrideMm` mang hai nghĩa: chiều dài của dây (bó không có bản vẽ) và số ép (bó có bản vẽ). Bó của dây lại được suy ra, nên tự đổi. Dây trong tủ nhập 450 mm, sau thuộc bó có bản vẽ: 450 che mất số tính thật | Hai trường riêng; mỗi trường chỉ đọc trong trường hợp của nó. Số ép luôn có dấu trên bảng cắt |
| R-03 | P0 | *Route via*: sửa bản vẽ làm hỏng đường đã ép thì app quay về đường ngắn nhất. Chỗ nói "có báo" (RT-02), chỗ nói "không có đường" (RT-07), còn bài kiểm tra báo việc đó (HARN009) đã dời sau v1 | Bỏ khỏi v1: bó dây hầu như luôn là hình cây, chỉ có một đường. Dữ liệu cũ giữ nguyên |

### Máy cỡ thật

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-04 | P0 | *Generate all* chỉ bắt đầu từ vách tủ hoặc giắc nối giữa. Máy thử: 88 trên 128 đoạn dây không vào bó nào. Máy không có tủ, như `machine-24v` hiện nay, thì không ra bó nào | Sau các chỗ đó, mỗi nhóm dây còn nối với nhau là một bó, bắt đầu từ giắc nhiều dây nhất |
| R-05 | P0 | *Add all* vào bó trống xếp 36 nhánh quanh một điểm; *Tidy* sau đó đặt 3 giắc chồng lên nhau | *Add all*, *Generate*, *Tidy* dùng chung một cách xếp: thân chính, nhánh gom theo vị trí lắp. Bài thử: 40 đầu, không đầu nào chồng nhau |
| R-06 | P0 | Bản in không đọc được: chữ 0,5 mm trên A3, 0,8 trên A2, 1,2 trên A1. Ở cỡ chữ 2 mm, riêng bảng của giắc 66 dây cao 26 cm, không vừa vùng vẽ của tờ A3 | Thân bó dài thì gấp thành nhiều hàng; giắc quá 24 dòng chia cột; chữ dưới 1,8 mm thì bảng sang tờ riêng. Đo thử gấp 3 hàng và tách bảng: A2 2,0 mm, A1 2,6 mm |
| R-07 | P0 | Bản vẽ không theo tỉ lệ, nhưng vị trí kẹp, nhãn và chỗ ống ruột gà bắt đầu không được in ra số nào. Thử: kẹp ở 137 mm, ống từ 213 mm, bản in không có cả hai. Ghi chú 3 trên tờ còn nói ống phủ hết đoạn, trong khi app tự chừa 30 mm | Kẹp, nhãn, nút xuyên vách in số mm; đầu ống khác mặc định in số mm; ghi chú nói đúng 30 mm |

### Nhìn thấy và tác động

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-08 | P0 | Dây không phải là vật chọn được trên trang harness. Bấm một dòng trong bảng thì chọn cả giắc; bấm dây trong danh sách chỉ sáng đường đi; không chọn được 5 dây để đổi cỡ một lần. Cỡ, màu, loại nằm trong cửa sổ giắc (F-38) | Dây và đầu dây là vật: bấm là chọn, Shift thêm, cạnh đó có ngay *Cỡ, Màu, Loại, Cos*; đổi cho một hay nhiều dây trong một bước. Ô *Tìm* hiểu điều kiện (`1.5 WH`, `>2.5`, `chưa có cos`, `tới X20`), kết quả chọn được hết. Bảng Wires của Schematic đã lọc và điền kiểu này |
| R-09 | P0 | Có yêu cầu nhưng chưa có màn hình, không có trong `features.md`: tạo cáp và cho dây vào cáp, đầu lưới chống nhiễu, hộp cầu chì có khe, dây dự phòng, cầu nối, cos pin, chiều dài tuốt, chừa đầu, đoạn võng, dây xoắn. Bước H3c và H4 (15 yêu cầu) ghi *Functions: -* | Làm mockup các phần này, thêm vào danh sách chức năng. `check-docs.mjs` báo khi một yêu cầu cần màn hình mà không nêu chức năng |
| R-10 | P1 | Mockup có hàng menu, thanh trên và khay công cụ; tài liệu kiến trúc nói dùng ribbon như Schematic; Schematic lại đã bỏ khay công cụ (D-65) | Trang harness dùng ribbon của app ở dạng thu gọn: hàng tab chính là hàng menu của mockup, bấm thì thả xuống (đã có, Ctrl+F1). Khay và thanh trên giữ như mockup |
| R-11 | P2 | *Select same* của Schematic chỉ chọn ký hiệu cùng linh kiện, không chọn dây cùng cỡ, cùng màu | Thêm cho dây |

### Việc đã rơi khỏi kế hoạch

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-12 | P0 | App chưa chuyển được giữa Schematic và Harness: nút trên thanh tiêu đề chỉ là chữ; ribbon, cột trái và phím tắt dựng một lần lúc mở. Việc này được hẹn tới U4.1 (`docs/ui/acceptance.md`, SH-04, SH-24), kế hoạch mới không có | Thêm vào P4 |
| R-13 | P0 | Không tạo được vỏ giắc trong app: số lỗ chỉ đọc, không có chỗ nhập cos hợp, nút bịt, gioăng, lõi cáp; nhập CSV cũng không. Thư viện có 2 vỏ, 2 cos, 0 gioăng, 0 cáp; 19 trên 26 cổng giắc chưa biết vỏ nào cắm vừa. CN-02 không nói làm gì khi chưa biết | P6 thêm biểu mẫu vỏ, cos, gioăng, cáp (không cần vẽ hình) và nhập CSV; *Chọn vỏ* theo số lỗ, hãng, kín nước, có *nhớ cho linh kiện này* |
| R-14 | P1 | Khi một chân đã có cos trên bó, sơ đồ từ chối gộp ký hiệu vào thiết bị khác hay tách thiết bị (`JOIN_HARNESS_DATA`, `CHANGE_PART_SPLIT_HARNESS`). Hẹn tới U4, kế hoạch mới không có | Cos, vỏ, cos vòng đi theo chân; chỉ từ chối khi hai lỗ trùng nhau |
| R-15 | P1 | Rơ-le có đế riêng là "một thiết bị hai linh kiện" (D-H14), nhưng code chỉ lấy chân của linh kiện chính (`DeviceParts.TryBody`) và không tài liệu nào nói chân rơ-le ứng với lỗ nào của đế | Đế là vỏ giắc của cổng rơ-le: lỗ theo tên chân, không cần dữ liệu mới. Người dùng vẫn thấy một thiết bị |
| R-16 | P1 | Hai yêu cầu không có chỗ lưu: khoảng cách đo trên máy được "giữ lại" (HR-136); "thay đổi từ lần xem trước" (HR-138) không nói so với mốc nào | HR-136 thêm trường ở sơ đồ nhánh; HR-138 dời theo phần phiên bản |

### Mô hình dữ liệu và kiến trúc

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-17 | P1 | Lớp bọc phải chọn, đổi, gỡ từng cái (D-H69) nhưng không có mã riêng và không giữ được dữ liệu của addon; `SelectionSet` không nhận ra nó. Danh sách cũ (CORE-C1) có việc này. `ProtectionKind` cũng thiếu ống co nhiệt | Thêm `Id`, `Ext` khi định dạng tệp còn mở |
| R-18 | P1 | Loại bọc, loại vật gắn trên bó là danh sách ghi cứng trong code, trong khi linh kiện và chức năng đã là dữ liệu mở (ADR 0023) | Loại = nhóm linh kiện trong thư viện (`electrical/harness/protection/…`). Công ty thêm nhóm *Ống xoắn* thì khay công cụ tự có |
| R-19 | P1 | Luật "dây thuộc bó có cả hai đầu trên bản vẽ" (derived-data §3, 3a) hỏi vị trí của cos vòng, mà vị trí đó lại hỏi bó của dây (§7): vòng tròn | Hỏi theo thiết bị: bó nào có chỗ cho cả hai thiết bị; hai bó cùng có thì để người dùng chọn |
| R-20 | P1 | Addon: (a) giao diện công cụ, cột, hình nằm ở bước 25, sau khi mọi công cụ đã viết; (b) `ReportBuilder` là danh sách cố định sáu bảng, nên câu "bảng của addon dùng được mà không cần gì thêm" ở D-H77 không đúng; (c) CR-49 mục 2 và 3 không thuộc bước nào; (d) nạp addon từ thư mục không có trong kế hoạch nào | Mỗi giao diện ra đời cùng thứ đầu tiên dùng nó (H2b cột, H2c công cụ, H3a hình, H8a bảng), addon thử lớn dần theo; H9a là nạp từ thư mục |
| R-21 | P1 | Addon đọc bó dây bằng hai cửa: `HarnessView` được hứa giữ ổn định, còn luật kiểm tra đọc thẳng kiểu của Engine | Luật cũng nhận `HarnessView` |
| R-22 | P1 | Bảng có lọc, trang thiết lập và khung vẽ nằm trong module Schematic; module Harness không được dùng, sẽ phải chép | P4 đưa ra bộ dùng chung (`Dcad.Sdk.Avalonia`, đã nêu ở D1 của `open-questions.md`). Addon cũng dùng được |
| R-23 | P1 | Giá trị mặc định của công ty lưu theo từng máy tính, và chưa có phần harness | Đặt trong thư viện công ty, cùng chỗ với khung tên |
| R-24 | P2 | Tờ bó dây nằm trong danh sách trang của Schematic, nhưng không nói bấm vào thì mở trang nào | Mở trang harness của bó đó |
| R-25 | P2 | Bản phát hành: 102 MB tệp gỡ lỗi thừa trên 227 MB. Biên dịch sẵn thì mở app còn 1,6 giây, thêm 46 MB | Cấu hình khi đóng gói |

### Tài liệu

| Mã | Mức | Phát hiện | Đề xuất |
|---|---|---|---|
| R-26 | P0 | Hai thiết kế nằm chồng nhau: trang Studio, và cách làm cũ bằng bảng gán, trang bảng giắc, cọc, cáp, khe cắm (sáu trang riêng). Có chỗ ghi "nếu khác nhau thì theo đoạn này" | Chỉ giữ cách làm của Studio; xem mục 3 |
| R-27 | P1 | Câu cũ còn sót: HR-71 nói kẹp nằm trên nút (D-H65 nói không); `cables.md` còn `ShieldA`; `topology.md` còn trang `harness.topology`; `workflow.md` §2, §3 và A-01 còn đề xuất theo vị trí; Q-H07 trỏ tới H10. Kế hoạch harness cũ (docs/06, 12, 13, `docs/ui/harness/`, U4 trong `PLAN.md`, M7) chưa ghi là đã thay | Sửa ngay; MC-57 làm luôn, không chờ H0c |

### Máy tham chiếu: xe nâng SkyTrak 6000M

Nguồn, số liệu và cách dùng: [reference-machine.md](../harness/reference-machine.md). Máy thật có 244 dây, 97 thiết bị, 31 mối nối, ba bó (khung xe, cabin,
tay điều khiển). *Generate all* chia đúng ba bó như nhà sản xuất; những chỗ sau thì hỏng:

| Mã | Mức | Phát hiện, và thấy ở đâu | Đề xuất |
|---|---|---|---|
| R-28 | P0 | 236 trên 356 đầu dây (hai phần ba) là **cos đấu trực tiếp**: cos vòng, cos ghim, cos chỉa, không có vỏ giắc. Thiết kế chỉ có cos vòng trên cọc; đầu trên lưỡi ghim hay vít thì không có chỗ trên bản vẽ (derived-data §7), không ai nhắc chọn cos, bảng vật tư thiếu 130 cos mà không báo | Một khái niệm cho mọi cos không vỏ, thay cho cos vòng (HADR-0009). Trên bản vẽ là từng đuôi dây có cos, số chân, số dây, như bản vẽ của nhà sản xuất; bấm vào là sửa |
| R-29 | P1 | Linh kiện nằm trong bó: bản đời sau của máy (SkyTrak 6036) có 4 đi-ốt và một cầu chì nối thẳng vào dây trong bó. D-H29 nói thiết bị không thuộc bó nào, nên bảng vật tư của bó thiếu chúng | Thiết bị *lắp trong bó*: nằm trên thân bó như mối nối, có trong bảng vật tư của bó |
| R-30 | P1 | Cọc không biết cỡ ren thì mockup ngầm coi là M8. Bó khung xe thật dùng cos vòng cho ba cỡ cọc | Cỡ ren ghi ở linh kiện, hoặc ở thiết bị khi chưa có linh kiện; chưa biết thì nói là chưa biết |
| R-31 | P0 | *Generate all* bỏ sót 2 dây: dây mát bắt vào thân đèn hậu. Thuật toán đi theo dây, không đi qua cổng khác của cùng một thiết bị | Đi qua mọi cổng của thiết bị; sau *Generate all* không dây nào ở ngoài mà không nói vì sao |
| R-32 | P0 | 151 chiều dài phải gõ cho cả máy, vì mỗi đầu đứng một nhánh riêng | Các đầu của một thiết bị chung một điểm rẽ; chọn nhiều đoạn, gõ một số cho tất cả |
| R-33 | - | Bảng dây in của chính nhà sản xuất tự mâu thuẫn ở 5 dây (dây 50 đầu này 70 inch, đầu kia 60; dây ở J1-18 chỗ số 9, chỗ số 4) | Không phải sửa gì: đây là lý do của D-H04, một mô hình |

## 3. Nên bỏ khỏi bản đầu

| Bỏ | Vì sao | Còn lại |
|---|---|---|
| Bó mặc định theo vị trí lắp (HR-04) | Studio không cần, chính bản đề xuất Studio đã ghi vậy | *Generate*, kéo thả, *Assign* từ sơ đồ. Bớt được một luật suy ra bó của đầu dây và một của dây |
| Trang bảng gán bó (HR-10) | Danh sách bó và kéo thả đã làm việc đó | Chọn nhiều thiết bị trên sơ đồ rồi gán |
| Ép đường đi | R-03 | Đường ngắn nhất |
| Năm trang bảng riêng: giắc, cọc, cáp, khe cắm, dây | Cùng dữ liệu với cửa sổ của từng thứ | Một trang *Bảng*: chọn bảng nào cũng được, lọc và điền hàng loạt |
| Thay đổi từ lần xem trước (HR-138) | R-16; phần *To do* đã nói việc cần làm | Làm cùng phiên bản của bó |

## 4. Thứ tự đề xuất

Kế hoạch cũ: thấy bản vẽ ở bước 13, bảng cắt ở bước 22, cửa sổ in ở bước 23. Rủi ro lớn nhất, *xưởng có làm được từ giấy này không*, được thử sau cùng.

| Mốc | Gồm | Bạn thử |
|---|---|---|
| **0. Sửa thiết kế** | Các điểm P0 trong tài liệu và mockup, không viết code | Mockup với sơ đồ một máy thật của bạn |
| **1. Bó đầu tiên ra giấy** | P2, P3, P4 (thêm R-12, R-22), P5, P6 (thêm R-13); H0, H1; H2a, H2b (in được tờ), H2c; H3a cùng cos vòng; bảng vật tư và bảng cắt | Một bó thật, từ sơ đồ tới giấy, thợ làm theo được |
| **2. Cả máy** | H2d, H2e, H3b (mối nối, điểm rẽ), H3c, H4, H5 | Một máy đủ tủ, cáp, hộp cầu chì |
| **3. Đủ cho xưởng, mở cho addon** | Phần còn lại của H8, H9a (nạp addon từ thư mục), H9b | A-01…A-10 |

- H0a, H0b, H0c chỉ là dữ liệu, làm được trong lúc chờ chủ dự án ký Schematic (P3).
- Bước không có gì để nhìn (H0a, H0b, H0c, H9a) không cần duyệt riêng: bài thử tự động là đủ.
- H2c (11 yêu cầu, 17 chức năng) và H2d (14 yêu cầu) còn to, chia đôi khi viết lại phiếu.

## 5. Doanh nghiệp tuỳ chỉnh được gì

| Công ty muốn | Hiện nay | Sau đề xuất |
|---|---|---|
| Khung tên, khung trang, ký hiệu, nhóm và thông số linh kiện | Được, là dữ liệu trong thư viện, chia sẻ bằng gói `.dcadlib` | Giữ |
| Đơn vị, vị trí lắp, giá trị harness mặc định | Lưu theo từng máy; harness chưa có | Trong thư viện công ty (R-23) |
| Loại bọc, kẹp riêng | Không | Dữ liệu thư viện (R-18) |
| Cột, thứ tự, tên cột của bảng vật tư, bảng cắt | Không | Mẫu bảng là dữ liệu. Danh sách cũ (CORE-C3) có ý này |
| Bảng riêng, công cụ riêng | Không | Addon (R-20) |
| Luật kiểm tra, trang thuộc tính, lệnh, định dạng xuất tệp | Được, bằng addon | Giữ |
| Cài addon | Phải build lại dcad | Chép vào thư mục (H9a) |

Hầu hết xưởng nhỏ không có người viết code, nên bốn dòng dữ liệu ở trên có ích hơn addon.

## 6. Giữ nguyên

Một mô hình, hai cách nhìn (D-H04). Dây nối chân. Đánh số theo cả tuyến dây. Bó không có bản vẽ cho dây trong tủ. Kết quả tính nằm trong Engine để CLI
và addon cùng dùng. Lệnh tách khỏi chỗ đứng trên menu (D-H84). Hiện hay ẩn theo từng bó (D-H82). Xoá đúng một thứ (D-H85). Cách làm từng bước với phiếu và
bài thử (D-H86).

## 7. Kế hoạch sửa

Mốc 0 của mục 4, làm ngày 2026-12-26. Mỗi điểm thành một quyết định trong [decisions.md](../harness/decisions.md) và được sửa trong mọi tệp nó đụng tới. Chưa có dòng code harness nào.

| Đợt | Việc | Xong |
|---|---|---|
| a | Máy tham chiếu: tìm, chép bảng dây, kiểm với danh sách vật tư của hãng, nạp vào mockup | [x] |
| b | 15 quyết định D-H87…D-H101, HADR-0009 | [x] |
| c, d | Ba lớp tài liệu | [x] |
| e | Kế hoạch ba mốc, 34 phiếu, nghiệm thu A-11, danh sách chức năng, hai bài kiểm | [x] |
| f | Mockup: dây là vật, cos trực tiếp, xếp bó cỡ thật, chia tờ, chiều dài thật thà, số mm trên bản in | [x] |
| g | Thử lại cả hai máy, ghi số đo | [x] |
| h | Tài liệu cũ ghi là đã thay | [x] |
| i | Mockup cho 9 chức năng chưa có màn hình (cáp, đầu lưới, dây xoắn, khe cắm, dây dự phòng, cầu nối, chọn vỏ khi chưa biết, linh kiện trong bó, trang *Bảng*) | [ ] trước bước của từng cái |

| Điểm | Thành | Còn lại |
|---|---|---|
| R-01, R-02, R-03, R-32 | D-H90; thử được trong mockup | - |
| R-04, R-05, R-06, R-07, R-31 | D-H91; thử được trong mockup | - |
| R-08, R-11 | D-H89; thử được trong mockup | - |
| R-09 | D-H93, F-58…F-66 | mockup, đợt i |
| R-10, R-12, R-22 | D-H94, bước P7 và P4 | - |
| R-13 | D-H95, bước P8 và P6 | - |
| R-14, R-15 | D-H96, bước H0c và H3c | - |
| R-16, R-17, R-18, R-19 | D-H97 | - |
| R-20, R-21 | D-H98, bước H2b, H2c, H3a, H8a, H9a | - |
| R-23 | D-H99, bước H9c | - |
| R-24 | architecture.md §2 | - |
| R-25 | - | việc đóng gói bản phát hành, không thuộc harness |
| R-26, R-27 | D-H100 | - |
| R-28, R-30 | D-H88, HADR-0009; thử được trong mockup | - |
| R-29 | D-H92, bước H3b | mockup, đợt i |
| R-33 | không phải sửa: lý do của D-H04 | - |

Chờ chủ dự án xem (G5 trong [acceptance.md](../harness/acceptance.md)). Được duyệt thì tệp này chuyển sang `done/`.
