# Rà soát kiến trúc 2026-12-26: sửa giao diện tiếp mà không vỡ app

Yêu cầu: giao diện và thao tác sẽ còn thay đổi nhiều; kiến trúc phải chịu được. Chỉ rà soát, chưa sửa code. Quyết định nằm ở
[CR-57](../ui/decisions.md) (đã duyệt, trừ bước 2). Commit đã rà: `c517a121`.

## 1. Phần vững, giữ nguyên

| Điều kiểm tra | Kết quả |
|---|---|
| Thay giao diện có đụng tới lõi không | Lần sửa lớn vừa rồi (CR-55, CR-56): 60 file ở hai module, 5 ở App, 4 ở Canvas, 1 ở Sdk; **0 file** ở Core, Engine, IO |
| Ranh giới giữa các phần | 28 bài kiểm tra kiến trúc giữ: module không gọi nhau, App chỉ nêu tên module ở một file, view không tự đặt màu và cỡ |
| Sửa bản vẽ | Mọi thay đổi là một lệnh có undo trên dữ liệu bất biến; lệnh sai bị từ chối, không để lại bản vẽ hỏng |
| Lỗi trong lệnh, ribbon, trang, add-on | Đã có hàng rào: báo lỗi, app chạy tiếp |

## 2. Chỗ có thể vỡ, xếp theo mức hại

### A. Dự án đã lưu không mở lại được (đã xảy ra)
Mở thử bản sao các dự án trong `samples/` bằng bản hiện tại: **6/6 dự án chủ dự án từng lưu đều bị từ chối** (lưu từ 08-11 đến 06-12), ví dụ
`devices.json: The JSON property 'part' could not be mapped`. Hai mẫu của repo mở được vì được ghi lại theo mỗi lần đổi.

- Nguyên nhân: định dạng đổi tại chỗ, số phiên bản luôn là 1 (CR-04). Trường lạ hay trường đã bỏ làm cả tệp bị từ chối.
- Cơ chế nâng cấp phiên bản đã có trong `ProjectFormat` nhưng chưa bước nào được viết.
- CR-04 đúng khi chưa có bản vẽ thật. Từ khi bắt đầu vẽ thật, đây là rủi ro lớn nhất.

### B. Một lỗi bất ngờ làm tắt cả app
- App không có chỗ bắt lỗi chung (`Dispatcher.UnhandledException` có sẵn, chưa dùng). Đã thử: lỗi trong một nút bấm đi thẳng lên vòng lặp chính, nơi
  không ai bắt. Mất tối đa 5 phút vẽ (chu kỳ tự lưu).
- Không có tệp nhật ký, nên sau khi tắt không biết vì sao.
- 66 chỗ chạy việc nền kiểu `_ = …Async()`: lỗi ở đó **không ai thấy**, người dùng chỉ thấy bấm mà không có gì xảy ra. 27 hàm `async void`: lỗi ở đó tắt app.

### C. Đổi giao diện làm mất chức năng hoặc trống màn hình mà không ai biết
- Bảng linh kiện trống toàn bộ ô từ 13-12 đến 26-12; gần 3500 bài kiểm tra không báo.
- App có 143 lệnh, 46 lệnh không nằm trên ribbon. Khi chuyển nút, không có gì kiểm tra lệnh đó còn chỗ bấm nào không; lần rồi phải liệt kê bằng tay.
- Module gọi nhau bằng tên lệnh dạng chữ (23 tên). Gõ sai hay đổi tên thì chỉ biết khi bấm.
- Một số bài kiểm tra tìm ô theo thứ tự ("ô chữ thứ hai"), nên đổi cột là hỏng dù app đúng.

### D. Ba file quá lớn, sửa gì cũng phải đụng
| File | Dòng | Số commit đụng tới (trong 495) |
|---|---|---|
| `MainWindowViewModel` | 2034 | 81 |
| `SchematicPages` | 2236 | 80 |
| `SheetEditorViewModel` (4 file) | 3870 | 73 (file chính) |

`SchematicPages` gồm nhiều việc không liên quan: danh sách trang, đi tới đi lui, chèn linh kiện, hộp thoại, đánh số dây. Trang Harness sẽ cần phần vẽ chung
(chọn, bắt điểm, phóng to, chạy công cụ) đang nằm lẫn trong `SheetEditorViewModel`.

### E. Việc nhỏ
- `Tools` và `Representations` của add-on được đăng ký nhưng không ai đọc (đã nêu ở CR-49).
- `dcad-cli` ghi là không bao giờ văng lỗi, nhưng gặp dự án định dạng cũ thì văng.
- `CLAUDE.md` dài 57 000 ký tự, phần lớn là lịch sử từng bước: luật quan trọng chìm trong đó, dễ bị bỏ sót.

## 3. Đề xuất, theo thứ tự

| Bước | Làm gì | Biết là xong khi |
|---|---|---|
| 1. Lưới an toàn | Bắt lỗi chung: tự lưu ngay, ghi nhật ký, báo cho người dùng, chạy tiếp nếu được. Việc nền chạy qua một hàm duy nhất có báo lỗi | Bài thử ném lỗi ở nút bấm và ở việc nền: app còn chạy, bản tự lưu có đủ, nhật ký có dòng lỗi. Kiểm tra kiến trúc cấm `_ = …Async()` trần |
| 2. ~~Cam kết định dạng tệp~~ (chủ dự án: đang phát triển, không cần; dự án cũ tạo lại) | Chốt định dạng hiện tại làm mốc. Từ đó mỗi lần đổi là tăng phiên bản, có bước nâng cấp và giữ bản gốc trước khi ghi đè | Mỗi phiên bản có một dự án mẫu cất lại và một bài kiểm tra mở được tất cả |
| 3. Kiểm tra khi đổi giao diện | Mỗi lệnh phải có ít nhất một chỗ bấm, hoặc nằm trong danh sách "chỉ gõ". Tên lệnh gọi chéo phải tồn tại. Ràng buộc dữ liệu hỏng thì bài chạy cả app báo đỏ | Bỏ thử một nút, đổi thử một tên lệnh, làm trống thử một bảng: cả ba đều báo đỏ |
| 4. Gọn tài liệu cho agent | `CLAUDE.md` chỉ giữ luật và bản đồ code; lịch sử chuyển sang `docs/` | Dưới 15 000 ký tự, không mất luật nào |
| 5. Tách ba file lớn | Từng lát, mỗi lát một việc, không đổi hành vi. Phần vẽ chung tách trước vì Harness cần. Thêm chặn: file không được dài hơn hiện tại | Sau mỗi lát, toàn bộ kiểm tra đạt mà chỉ đổi tên trong bài kiểm tra |
| 6. Cửa cho add-on (CR-49) | Làm khi có add-on hoặc Harness cần thật | Theo CR-49 |

Nên làm 1, 3, 4 trước khi sửa giao diện tiếp: mỗi bước nhỏ và không đổi cách dùng app. Bước 5 làm trước Harness.

## 4. Đã quyết
Dự án cũ không mở được thì tạo lại, định dạng tệp vẫn đổi tự do trong lúc phát triển (chủ dự án, 2026-12-26). Hỏi lại trước bản phát hành đầu tiên.
