# StairDrawer

Plugin AutoCAD để vẽ mặt bằng, mặt cắt và trích chi tiết cầu thang thẳng, chữ L, chữ U; bổ sung đường dốc tiếp cận thẳng, chữ L/U hoặc theo đường dẫn. Giao diện WPF có preview, thông số cấu tạo, lan can và vết cắt A–A có thể điều chỉnh cho cầu thang.

![Preview mặt cắt thang chữ U và lan can kính](docs/images/stair-section-preview.png)

## Mở công cụ

Sau khi nạp plugin, mở **TH Tools** trên ribbon hoặc nhập lệnh:

| Icon | Nút trên ribbon | Lệnh | Công dụng |
| --- | --- | --- | --- |
| ![Vẽ thang](docs/images/draw-stair.png) | **Vẽ cầu thang** | `STAIRDRAW` | Giao diện riêng để vẽ mặt bằng hoặc mặt cắt cầu thang. |
| ![Trích chi tiết](docs/images/extract-detail.png) | **Trích chi tiết** | `STAIRDETAIL` | Tự trích cả bậc thang và mũi bậc từ mặt cắt đã có. |
| — | **Vẽ Ramp dốc** | `RAMPDRAW` | Giao diện riêng cho ramp thẳng, chữ L/U, theo LINE/polyline, chi tiết lan can và cấu tạo sàn. |
| — | **Vẽ lan can** | `RAILDRAW` | Vẽ lan can theo điểm hoặc theo LINE, PLINE, CIRCLE, ARC. |

Ribbon dùng chung tab **TH Tools** với TPL (`TH_TOOLS_TAB`), có các panel **Cầu thang**, **Ramp dốc** và **Lan can**. Có thể dùng StairDrawer độc lập khi chưa cài TPL.

## Chức năng

### Lan can theo tuyến

Chạy `RAILDRAW` hoặc chọn **TH Tools → Lan can → Vẽ lan can**.

1. Chọn **Diem** để bấm các điểm tim lan can. Nhấn Enter để kết thúc tuyến hở hoặc chọn **Khep** sau ít nhất ba điểm để khép vòng. Chọn **CoSan** để dùng một LINE, PLINE, CIRCLE hoặc ARC làm tim. Đường đã chọn được giữ nguyên.
2. Chọn **Inox** cho mẫu ramp hai tầng tay vịn, trụ tròn và thanh ngang, hoặc **Sat** cho mẫu cầu thang có nan đứng.
3. Bấm vị trí đặt mặt đứng triển khai hoặc nhấn Enter để chỉ vẽ mặt bằng. Trụ được chia tự động theo chiều dài tuyến. Mỗi cấu kiện có đường bao polyline riêng, Width = 0.

Mặt bằng theo tọa độ của tuyến gốc. Mặt đứng triển khai lấy cao độ chân trụ từ Z trên tuyến, vì vậy tuyến 2D cho mặt chân bằng và tuyến 3D theo cao độ đã vẽ. CIRCLE, ARC và các đoạn cung của PLINE dùng cung thật trên mặt phẳng song song WCS XY; hỗ trợ cả PLINE hở, PLINE kín và 3DPOLY gồm đoạn thẳng.

### Đường dốc tiếp cận

Chạy `RAMPDRAW` hoặc chọn **TH Tools → Ramp dốc → Vẽ Ramp dốc**. Chọn **Thẳng**, **Chữ L**, **Chữ U** hoặc **Theo LINE / Polyline**; nhập chênh cao, bề rộng thông thủy, chiều dài chiếu nghỉ, khe thông thủy giữa hai bản dốc chữ U và chiều dày sàn nền ngang; chọn **Có gờ / Không gờ** (mặc định Có gờ). **Độ dốc khóa cố định 1:12 trong cả giao diện và bộ tính hình học.** Mặc định: chênh cao **600 mm**, rộng **1500 mm**, chiếu nghỉ **1500 mm**, khe **200 mm**, sàn nền **150 mm**.

- Chọn **Mặt bằng**, **Mặt cắt triển khai**, **Chi tiết lan can** hoặc **Chi tiết sàn dốc**. Preview tự chuyển theo loại đã chọn; lệnh ghi nhớ lựa chọn cho lần vẽ tiếp theo. Mặt cắt là **triển khai dọc theo tuyến trụ lan can bên phải**, gồm cả các khúc quay và chiếu nghỉ, dùng đúng các tim trụ của mặt bằng. Chiều dài dim lấy trên tuyến lan can này.
- **Chi tiết sàn dốc** gồm C–C dọc giữa lối đi (nối chiếu nghỉ–dốc 1:12–chiếu nghỉ), D–D ngang tại chiếu nghỉ trên +100/liên kết mép sàn và mặt bằng rãnh chống trượt chữ V. Hình học 1:1 mm, DIM AutoCAD thật ở tỷ lệ chú thích 1:5, hatch phân biệt các lớp và leader vật liệu sửa được trong DWG. Chọn **Vữa nhám 20 mm** hoặc **Đá nhám 20 mm + vữa lót 20 mm**. **Sàn nền BTCT và đáy nằm ngang**, chiều dày nhập riêng (mặc định 150 mm), đo theo phương đứng. Phía trên sàn là **phần tạo dốc có chiều dày tăng dần** đến chiếu nghỉ trên; mặt đi luôn 1:12. Các lớp hoàn thiện 20 hoặc 40 mm đo vuông góc mặt dốc. DIM, hatch và leader tách rõ sàn nền ngang, phần tạo dốc và lớp hoàn thiện; không vẽ đáy sàn nền nghiêng theo mặt dốc. Các mặt cắt ramp/lan can dùng chung cấu tạo, giữ nguyên cao độ mặt đi hoàn thiện và cao độ tay vịn. Có gờ: gờ 150×100 nối xuống phần tạo dốc qua chiều dày hoàn thiện, đế trụ ở giữa mặt gờ; liên kết theo hồ sơ kết cấu. Không gờ: đế đặt trên mặt hoàn thiện, neo vào bản BTCT bên dưới. Chế độ chi tiết không yêu cầu chọn tuyến. Các lớp 20 mm là phương án thiết kế mẫu, **không phải chiều dày bắt buộc của QCVN**; cốt thép, mác bê tông, neo và xử lý nước theo hồ sơ công trình.
- Dốc thẳng đi theo một trục, có chiếu đầu/cuối; tự thêm chiếu nghỉ dọc trục khi phần dốc vượt **9000 mm**. Chiếu quay 90° của dốc chữ L là một ô vuông: cạnh trong theo kích thước chiếu nghỉ, cạnh phủ bì cộng hai dải biên. Mẫu theo polyline có một góc vuông cũng dùng ô vuông này.
- Chữ L/U có hai vế chính cùng chênh cao. Mỗi phần dốc dài quá **9000 mm** được chia thêm bằng chiếu nghỉ phẳng; tổng chiều dài phần dốc luôn bằng **12 × chênh cao**. Chiếu nghỉ đầu/cuối rộng và dài ≥1400 mm; chiếu chữ U có chiều sâu thông thủy ≥1400 mm sau khi trừ tay vịn. Khe hai vế là **khe thông thủy giữa hai mép ngoài bản dốc**, không gồm phần rộng đặt lan can/gờ. Khoảng cách tim hai vế = rộng thông thủy + hai dải biên (150 mm/bên có gờ hoặc 100 mm/bên không gờ) + khe. Khe cần ≥ chiều dài chiếu nghỉ − bề rộng dốc để các chiếu đầu/cuối không chồng nhau.
- Mặt bằng thể hiện **rãnh chống trượt chữ V hình mũi tên, đỉnh hướng lên dốc**, bước nét quy ước **150 mm**. Họ rãnh nghiêng 45° được kéo dài rồi **cắt theo biên mặt dốc ở cả hai đầu**, bổ sung cả các mũi tên ngắn để phủ các vùng tam giác trước đây bị bỏ trống. Bề ngang ký hiệu chạm hai mép mặt lối đi: khi có gờ dừng ở mép trong gờ; khi không gờ chạm mép bản dốc. Không vẽ rãnh lên phần gờ nâng cao hoặc chiếu nghỉ. Mỗi chữ V liền là một **polyline 3 đỉnh, Width=0**; nhánh bị cắt rời ở biên là polyline 2 đỉnh riêng, không nối giả bằng nét ngang. Rãnh nằm trên layer `RAMP-GROOVES`, nét mảnh 0,13 mm. Nhãn **RAM DỐC i=8.33%** có khoảng nền trống để đọc rõ. Mũi tên đi lên vẫn theo cầu thang `Codex/New`: đường hướng liên tục, nét đầu đậm và đầu chữ V rộng nét 45 mm; rẽ theo tuyến L/U. Có dim bề rộng thông thủy/chiều dài vế. Mặt cắt có bản BTCT hatch `M_BTCT`, dim thật cho từng đoạn, chiều dài tổng, chênh cao và tay vịn.
- Nét rãnh là **quy ước thể hiện mặt chống trượt**, không phải kích thước thi công rộng/sâu rãnh. Mục 2.2.3 QCVN 10:2024/BXD yêu cầu bề mặt cứng, không gồ ghề và không trơn trượt; mục này không quy định bước, bề rộng hoặc chiều sâu xẻ rãnh. Cấu tạo và vật liệu chống trượt thực tế cần được xác định theo công trình.
- Tay vịn liên tục **hai bên**, hai tầng **700/900 mm đo tới mặt trên ống**. Mẫu ảnh được dựng bằng **inox 304 Ø40×1.5 mm**, kéo dài thẳng **300 mm** trước khi uốn nối hai tầng bằng **vòng U bán kính tim R100** ở cả hai đầu. Mỗi thanh uốn là một polyline kín riêng, hai đầu tiếp giáp chính xác tại giữa vòng U. Khoảng thông thủy đo giữa hai mặt trong tay vịn.
- Lan can dùng **trụ tròn inox 304 Ø50×2 mm**, bước tim theo phương ngang ≤1200 mm, đế Ø70×8 mm. **Có gờ:** gờ BTCT **rộng 150 × cao 100 mm**, tim trụ ở giữa gờ, đế Ø70 chừa **40 mm mỗi bên**; toàn bộ chân trụ và đế nằm trên mặt gờ, không xuyên xuống mặt lối đi. Có 6 thanh ngang Ø20×1.5; khe đứng khoảng 91.3–91.4 mm. **Không gờ:** không có hình học/ghi chú gờ trong các hình chiếu, trụ và đế đặt trực tiếp trên mặt dốc; 7 thanh ngang Ø20×1.5, thanh thấp nhất có mép dưới cao **30 mm**, các khe phía trên khoảng 98.5–98.6 mm. **Tay vịn luôn cao 700/900 mm từ mặt lối đi hoàn thiện**, không cộng thêm chiều cao gờ. Neo và khả năng chịu lực theo thiết kế kết cấu thực tế.
- Trụ tròn, đế và đầu U dùng cung tròn thật trong Pline, Width=0. Mặt bằng thể hiện trụ và đế bằng các polyline tròn riêng, phía ngoài bề rộng thông thủy. Tim trụ và nhịp khoang lấy từ cùng tuyến hình học với mặt cắt dọc; chân trụ được kiểm tra cao độ trên bản dốc / chiếu nghỉ thực. Tuyến trong chữ U ôm vào phía chiếu nghỉ để chân trụ không rơi vào khe hai vế. Mặt bằng chiếu đủ đoạn kéo dài thẳng 300 + bán kính U 100 + bán kính ống 20 = **420 mm** tới mép ngoài đầu U. Hai tầng tay vịn và sáu thanh ngang trùng hình chiếu bằng; chỉ vẽ đường bao thấy của tay vịn và thanh ngang cao nhất, có gá ở mỗi tim trụ. Mặt cắt thể hiện đủ trụ, đế, thanh ngang, gá và hai tay vịn đầu U; dùng mặt nạ riêng của tay vịn để che phần phía sau mà vẫn giữ nguyên từng cấu kiện. **Leader vật liệu có trong cả mặt bằng, mặt cắt và chi tiết**; xuất thành **Leader AutoCAD có đầu mũi tên, liên kết MText** để sửa nội dung trong DWG. Preview vẽ cùng dữ liệu ghi chú.
- **Chi tiết lan can** vẽ hình học thật 1:1 mm, dim ở tỷ lệ chú thích 1:5: **A–A qua tim trụ** hai bên (thấy trụ/gá/đế, các thanh ngang kết thúc tại mặt trụ); **B–B giữa khoang** (thấy hai tay vịn và 6 hoặc 7 tiết diện ống ngang tùy lựa chọn gờ), mặt đứng và mặt bằng cùng tim trụ, tay vịn gắn tường (hở 40 mm tới mặt ngoài ống), đầu nối U R100 và đoạn kéo dài thẳng 300 mm, gờ tùy chọn 150×100 mm, mặt đứng lan can và mặt bằng chân trụ. Vị trí cắt A/B đánh dấu trên mặt bằng của cùng mẫu mặt đứng. Mặt cắt lấy giao trực tiếp với các cấu kiện mặt đứng, kể cả tiết diện elip khi cắt đứng qua ống nghiêng 1:12; mặt cắt ống rỗng thể hiện cả mép ngoài và mép trong. DIM thật thể hiện Ø40, Ø50, Ø70, đế dày 8, bước trụ 1200 và khe ngang thực tế. Leader chỉ rõ inox 304, đường kính ngoài × chiều dày từng loại ống, gá và chân trụ. Chế độ chi tiết không yêu cầu chọn tuyến.
- Căn cứ mục **2.2.3–2.2.4, Hình 4–7** của [QCVN 10:2024/BXD](https://congbaocdn.chinhphu.vn/CongBaoCP/VanBan/2024/8/42501/51309-1-2024947-94806-2024-tt-bxd.pdf): dốc ≤1:12; tay vịn cao 900 mm, tầng bổ sung 700 mm, kéo dài ≥300 mm, hở tường ≥40 mm, gờ ≥50 mm. Công cụ chọn dốc đúng 1:12. Mục 2.2.4 yêu cầu gờ an toàn hoặc rào chắn tại cạnh có khoảng trống; vì vậy khi tắt gờ, mẫu bổ sung thanh chắn thấp. Gờ khi bật được chọn 150×100 mm để đỡ đế Ø70, không phải bề rộng bắt buộc trong QCVN. **QCVN 10 không ấn định tiết diện ống, số thanh ngang, bước trụ hoặc cấu tạo chân**; các kích thước inox trên là lựa chọn thiết kế theo ảnh, không suy ra kích thước thực của công trình trong ảnh. Quy cách hiện tại dùng đường kính ngoài số tròn Ø20 / Ø40 / Ø50 mm theo yêu cầu. Bước trụ, chiều dày ống, liên kết neo và chịu lực cần đối chiếu thiết kế kết cấu của công trình.

Với **Theo LINE / Polyline**, vẽ sẵn `LINE` hoặc **lightweight polyline hở từ 2–64 đỉnh**, chỉ gồm đoạn thẳng và nằm trên mặt phẳng song song **WCS XY**. Sau khi bấm **Chọn tuyến và vẽ**, chọn tuyến; chọn **Giu/Dao** để giữ hoặc đảo hướng đi lên. Mặc định đầu LINE/đỉnh đầu polyline là chân dốc. Tuyến gốc được giữ nguyên. **Ô chênh cao bị khóa: chênh cao thực = tổng chiều dài phần dốc sau khi trừ chiếu nghỉ / 12**, được báo tại command line. Ví dụ LINE dài 20000 mm với chiếu nghỉ 1500 mm: hai chiếu đầu/cuối và một chiếu giữa chiếm 4500 mm; phần dốc 15500 mm, cao **1291,667 mm**. Công cụ không ép tuyến có sẵn theo chênh cao của mẫu.

Góc tuyến được bố trí chiếu nghỉ; đỉnh thẳng hàng không tạo chiếu nghỉ giả. Đoạn nối ngắn giữa hai góc vuông của tuyến chữ U được gộp thành một chiếu quay đầu phẳng, với khoảng cách tim hai vế ≥ bề rộng thông thủy + 300 mm khi có gờ, hoặc +200 mm khi không gờ. Đoạn dài được chia thêm chiếu nghỉ để từng vế ≤9000 mm. Nếu tuyến quá ngắn, có cung tròn, góc đổi hướng quá 135°, cao độ ngoài khoảng 10–10000 mm hoặc các phần dốc/chiếu nghỉ chồng nhau, công cụ báo lỗi trước khi vẽ. Preview theo tuyến là mẫu chữ L có ghi chú rõ; tuyến thực được tính sau bước chọn trong AutoCAD.

Mặt bằng theo tuyến được đặt đúng WCS XY và cao độ Z của tuyến. Với mẫu thẳng/L/U, chọn điểm chèn/hướng của loại bản vẽ đã chọn; mặt cắt theo tuyến cũng yêu cầu điểm chèn/hướng. Lệnh chỉ hỏi vị trí của hình đang vẽ. Esc ở bất kỳ bước chọn nào sẽ hủy toàn bộ lần vẽ; hình được ghi trong **một transaction**, một lần Undo của command. Chế độ command modal chạy trên main thread; không dùng transaction khi đang hiện cửa sổ hoặc chờ chọn điểm. Build kiểm tra dùng `-p:DeployAutoCADBundle=false` để giữ nguyên bundle đã cài.

### Mặt bằng

- Thang thẳng, chữ L, chữ U; thang thẳng có tùy chọn thêm chiếu nghỉ.
- Thang chữ U có thể thêm vế giữa hai chiếu nghỉ và chia từng chiếu thành các bậc chéo theo số lượng nhập.
- Số bậc lẻ đặt vào từng bậc, tính cả bậc vế giữa và bậc chéo.
- Tùy chọn vẽ lan can; tay vịn có hai mép và hai đầu, bề rộng 50 mm, cạnh gần cách mép bậc 50 mm.
- Lan can mặt bằng thể hiện bằng đường bao liên tục như lan can sắt; không chia tấm kính, không vẽ phụ kiện và không có lựa chọn mẫu lan can ở chế độ mặt bằng.

**Quy tắc cấu kiện lan can áp dụng cho cả cầu thang và ramp:** mỗi tay vịn, trụ chính, nan đứng, thanh ngang và gá đỡ được giữ thành một polyline đường bao kín riêng, **Width toàn cục và Width từng đoạn bằng 0**. Không Boolean-union nhiều cấu kiện thành đường bao khoảng rỗng và không cắt polyline thành chuỗi nét mất ý nghĩa. Phần bị che xử lý bằng thứ tự vẽ và mặt nạ của từng cấu kiện; hình học gốc của cấu kiện vẫn nguyên vẹn trong DWG. Chân trụ cầu thang đặt trọn trên mặt bậc/chiếu nghỉ hoàn thiện, tránh mép cổ bậc; chân trụ ramp bám mặt dốc theo cả chiều rộng trụ.
- Preview có dim kích thước và vết cắt A–A. Kéo vết cắt trong preview hoặc đảo hướng nhìn để cập nhật mặt cắt tương ứng.

### Mặt cắt

- Thể hiện phần bị cắt và phần nhìn thấy theo vết A–A; vế quay 90° của thang chữ L được chiếu đứng theo hướng nhìn.
- Thang chữ U giữ vế trên quay ngược, chồng hình như mặt cắt chữ U; thể hiện các bậc giữa, bậc chéo, cạnh bậc và chiều dày đá.
- Hai đường tim trục thể hiện cốt sàn dưới, sàn trên và chiều cao tầng.
- Preview và bản vẽ dùng chung dim chiều cao tầng, cao độ từng vế, chiều dài tổng/vế/chiếu nghỉ, một cặp bề rộng–chiều cao bậc và chiều cao lan can khi có. Trong DWG, đây là đối tượng DIM thật, dùng kiểu dim tương tự Callout; cốt `±0.000` và cốt tầng trên cũng được vẽ.
- Đầu bản thang bắt đầu tại chân thang, không thêm đoạn sàn ngang phía dưới.
- Lan can sắt hoặc kính; tay vịn rộng 50 mm, trụ tại chiếu nghỉ/vế giữa rộng 20 mm.
- Kính được cắt tại cốt sàn hoàn thiện `±0.000`. Với sập âm sàn, profile đi theo đường hoàn thiện; phần kính nhìn thấy bắt đầu phía trên miệng sập, không vẽ chồng phần ngàm chìm vào kính.

### Liên kết lan can kính

Trong chế độ **Mặt cắt**, chọn **Lan can kính** rồi chọn cấu tạo:

| Cấu tạo | Liên kết được thể hiện |
| --- | --- |
| **Kính có trụ** | Trụ có chiều dày, bản mã chân trụ, kẹp giữ mép kính và đầu trụ tiếp giáp tay vịn. |
| **Kính không trụ – Pad đơn** | Pad tại các vị trí đỡ tấm kính; kính kéo xuống vùng liên kết với bản thang; kẹp và giá đỡ nối kính với tay vịn. |
| **Kính không trụ – Pad đôi** | Hai pad theo chiều cao tại mỗi vị trí đỡ, cùng liên kết kính–tay vịn. |
| **Kính không trụ – Sập âm sàn** | Profile chân kính, kính ngàm vào profile và giá đỡ tay vịn tại phần nhìn thấy. |

Có thể nhập **chiều dày kính 6–40 mm** và **khe giữa tấm 5–50 mm**; mặc định 12 và 10 mm. Các lựa chọn cấu tạo chỉ áp dụng cho mặt cắt; mặt bằng luôn dùng đường bao lan can liên tục. Tay vịn kính và sắt nối qua chiếu nghỉ, vế giữa chữ U và chỗ quay chữ L; từng cấu kiện kim loại giữ polyline riêng, không gộp ở mối nối.

Không vẽ nét thân vít, bu lông hoặc đầu neo chìm trong mặt bậc. Với kính không trụ, pad, profile và giá đỡ chỉ thể hiện ở phần nhìn thấy; không thể hiện các liên kết này ở vế/chiếu bị cắt qua. Quy tắc này cập nhật theo vị trí A–A và hướng nhìn; pad nhìn thấy vẫn được giữ khi lật mặt cắt.

Các chi tiết liên kết là hình học minh họa cấu tạo; kích thước pad, bản mã, profile và neo cần chốt theo hệ phụ kiện và thiết kế kết cấu thực tế. Tham khảo kiểu liên kết: [pad điểm của SADEV](https://www.sadev.com/products/glass-balustrades/glass-railing-post/slab-nose-points/000110/), [giá tay vịn kẹp kính](https://www.sadev.com/products/glass-balustrades/handrails/on-support/glass-clamped-handrail/).

![Lan can kính có trụ](docs/images/glass-with-posts.png)

![Lan can kính không trụ dùng pad đôi](docs/images/glass-double-pad.png)

![Lan can kính không trụ dùng sập âm sàn](docs/images/glass-recessed-channel.png)

Các kích thước mặc định chính: **chiều cao tầng 3600 mm**, **chiều rộng mặt bậc 250 mm**. Thông số được nhập theo đơn vị bản vẽ; các giá trị mặc định và preview được thiết kế cho bản vẽ milimét. Hình học nằm trên WCS XY tại cao độ Z của điểm chèn.

### Cấu tạo và hatch

| Phần | Thể hiện |
| --- | --- |
| Bản thang BTCT | Hatch tùy chỉnh `M_BTCT`, scale **10**, được đóng kèm bundle. |
| Bậc xây gạch | Hatch `ANSI31`; scale 4 trong bản vẽ metric. |
| Kính lan can | Hatch `AR-RROOF`, scale **10**, màu kính nhạt, trong suốt 75%; liên kết với đường bao từng tấm. |
| Đá mặt bậc | Có chiều dày, mũi nhô 20 mm và cạnh vát; sàn tầng trên có mũi nhô tương ứng. |
| Vữa mặt bậc/sàn | Khoảng trống dày **20 mm** giữa kết cấu/gạch và đá hoàn thiện. |
| Vữa cổ bậc | Khoảng trống dày **15 mm** giữa gạch và lớp ốp cổ bậc. |

Mẫu kính có tên chuẩn **AR-RROOF** trong AutoCAD, dùng dấu gạch ngang. Preview thể hiện cùng mẫu hatch. Các lớp vữa chỉ thể hiện tại phần bị cắt qua; giữ nguyên vị trí hoàn thiện, chiều rộng mặt bậc và chiều cao bậc. Khi in độ trong suốt của hatch, bật **Plot transparency** trong thiết lập in.

## Cách vẽ thang

1. Chạy `STAIRDRAW` hoặc bấm **Vẽ thang** trên ribbon.
2. Chọn **Mặt bằng/Mặt cắt** và loại thang.
3. Nhập kích thước, số bậc, chiếu nghỉ/bậc chéo và tùy chọn lan can. Xem kết quả trên preview.
4. Điều chỉnh A–A khi cần chọn vị trí cắt và hướng nhìn.
5. Bấm **Vẽ**, chọn điểm chèn và điểm xác định hướng trục X trong AutoCAD.

Trong chế độ mặt cắt, bấm **Vẽ và trích** để tạo mặt cắt dạng block và tự trích cả hai chi tiết sau khi đặt thang. Esc hủy bước chọn đang thực hiện.

## Trích chi tiết thang

### Từ mặt cắt đã có

1. Chạy `STAIRDETAIL` hoặc bấm **Trích chi tiết**.
2. Chọn một block mặt cắt, hoặc chọn toàn bộ các nét rời thuộc mặt cắt. Các nét nguồn được giữ nguyên.
3. Công cụ tự chọn vùng có cấu tạo bị cắt qua và tạo **chi tiết bậc thang 1:10** cùng **chi tiết mũi bậc 1:5**, không mở hộp nhập thông số, không yêu cầu chọn tâm hoặc điểm đặt.

Vị trí trích, bán kính, chiều dày đá, dim, ghi chú và số chi tiết đều được xác định tự động. Hai hình được xếp thành cột ở khoảng trống bên phải mặt cắt, tránh các đối tượng đã có; mỗi hình cùng viền, dim và ghi chú được tạo thành một group để di chuyển. Khung nhìn tự mở rộng để thấy kết quả.

![Tự trích chi tiết bậc thang và mũi bậc](docs/images/automatic-stair-details.png)

Trước khi chốt dim, text và ký hiệu, công cụ thử khung **A3 ngang 420×297** phóng theo hệ số **5, 10, 15, 20, …, 1000**. Chọn hệ số nhỏ nhất chứa được toàn bộ mặt cắt, hai chi tiết, dim, ghi chú và ký hiệu theo cả chiều rộng lẫn chiều cao. Với bố cục cột bên phải đang dùng, khung này có diện tích thừa nhỏ nhất trong các hệ số được thử; khung chỉ dùng để tính toán, không vẽ thêm hình chữ nhật. Bố cục thử không vừa được rollback, không để lại đối tượng. Không lấy tỷ lệ từ `DIMSCALE` và không thay đổi biến này.

Với hệ số được chọn là **N**, dim dùng `Dimscale=N`, chữ dim và ghi chú cao **2×N**, tiêu đề cao **4×N**; ký hiệu trích có bán kính **6×N**, chữ số cao **2,5×N**, tương tự Callout. Dim dùng Arial, tick kiến trúc, khoảng hở chữ 0,6, nét gióng cố định 6 và một chữ số thập phân, bỏ số 0 thừa. Dimstyle có tên riêng `STAIR-DETAIL-CALLOUT-N` để giữ nguyên các dimstyle cũ.

Hai chi tiết vẫn trình bày **1:10** và **1:5**. Ví dụ, chọn **N=50** thì hình bậc phóng **5 lần**, mũi bậc phóng **10 lần**; dim luôn ghi kích thước đo trên nguồn. Hình được xoay về phương ngang và ẩn lan can để đọc cấu tạo. Command line báo tỷ lệ A3 và chiều cao chữ sau khi trích.

Nếu bố cục cột không vừa A3 ở các tỷ lệ được thử, công cụ báo lỗi và rollback toàn bộ lần trích. Trường hợp này có thể xảy ra khi mặt cắt bị phóng quá lớn: kích thước trên giấy của chi tiết 1:10/1:5 đã vượt khung, nên tăng hệ số A3 không giải quyết được.

Kết quả gồm block có XClip tròn, viền nét đứt, ký hiệu tại nguồn, số/tên chi tiết, tỷ lệ, dim và ghi chú. Dim lấy từ hình học thực tế, không cố định ở 250 mm. Ghi chú chỉ được tạo khi tìm thấy vật liệu tương ứng trong vùng trích.

- Nhận diện đa tuyến trên layer `STAIR-FINISH`, `STAIR-BRICK`, `STAIR-CONCRETE` do StairDrawer tạo, kể cả khi block xoay, lật hoặc đổi tỷ lệ. Cần có ít nhất hai bậc cắt dọc với đá và gạch xây; công cụ bỏ qua vế chỉ nhìn thấy và thông báo khi mặt cắt không đủ cấu tạo để trích.
- Chi tiết bậc có dim bề rộng/chiều cao thực và các ghi chú đá, gạch, BTCT. Chi tiết mũi bậc có hai ghi chú đá mặt bậc và cổ bậc; chiều dày lấy từ hình học.
- Chi tiết giữ hình học tại thời điểm tạo; sau khi sửa mặt cắt nguồn, cần trích lại.
- Crop được lưu trong DWG và giữ khi copy block chi tiết sang DWG khác. Bật chọn group (`PICKSTYLE` có giá trị 1 hoặc 3) để chọn cả bộ trình bày.
- Ký hiệu trích được đặt tại nguồn và đánh số tiếp theo các chi tiết đã có. Callout là tùy chọn; không cần cài thêm để dùng luồng trích tự động.

## Yêu cầu và build

- Windows 64-bit, .NET Framework **4.8**.
- .NET SDK hoặc Visual Studio có hỗ trợ build WPF/net48.
- Các managed DLL của AutoCAD: `AcCoreMgd.dll`, `AcDbMgd.dll`, `AcMgd.dll`, `AdWindows.dll`.
- Đã build và kiểm tra trên **AutoCAD 2023 (R24.2)**. Khi dùng AutoCAD phiên bản khác, build với DLL của phiên bản đó. AutoCAD 2025 trở lên cần bản plugin .NET 8 riêng.

Build bản Release mà chưa cài vào AutoCAD:

```powershell
dotnet build .\StairDrawer.sln -c Release -p:Platform=x64 `
  -p:AutoCADManagedDir="C:\Program Files\Autodesk\AutoCAD 2023" `
  -p:DeployAutoCADBundle=false
```

Kiểm tra ramp (hình học và render WPF), thêm `-Native` để kiểm tra DIM/hatch/đối tượng thật bằng AutoCAD Core Console và tạo DWG mẫu trong `artifacts/ramp-checks`:

```powershell
.\tests\Run-RampChecks.ps1 -Native -AutoCADManagedDir "C:\Program Files\Autodesk\AutoCAD 2023"
```

Script kiểm tra không cài bundle. Các kiểm tra bao gồm dốc cố định 1:12, tự tính cao độ theo LINE/polyline, mốc 9000 mm, chiếu quay chữ U, đỉnh thẳng hàng/đảo tuyến, mặt trên tay vịn 700/900, kích thước chi tiết thật và rollback khi vẽ lỗi.

Có thể dùng biến môi trường `ACAD_MANAGED_DIR` thay cho `AutoCADManagedDir`. Các Autodesk DLL chỉ dùng làm tham chiếu, không được copy hoặc phát hành cùng plugin.

Bundle được tạo tại:

```text
bin\x64\Release\net48\StairDrawer.bundle\
├── PackageContents.xml
└── Contents\Windows\
    ├── StairDrawer.dll
    ├── StairDrawer.pdb
    └── M_BTCT.pat
```

Build tự lấy series từ `AcMgd.dll` để điền `SeriesMin`/`SeriesMax` trong manifest của bundle. Ví dụ, build với API AutoCAD 2023 sẽ tạo manifest **R24.2**. Có thể chỉ định `-p:AutoCADSeries=R24.2` khi cần ghi đè. File `PackageContents.xml` tại gốc repo là mẫu đầu vào; dùng manifest trong bundle đã build khi cài.

### Cài đặt

1. Lưu bản vẽ và đóng AutoCAD trước khi thay DLL đang được nạp.
2. Copy toàn bộ thư mục `StairDrawer.bundle` đã build vào:

   ```text
   %AppData%\Autodesk\ApplicationPlugins\StairDrawer.bundle
   ```

3. Mở AutoCAD. Plugin được nạp tự động; mở **TH Tools → Cầu thang** hoặc nhập `STAIRDRAW`/`STAIRDETAIL`.
4. Nếu ribbon đang ẩn, dùng lệnh `RIBBON` để mở lại.

Bỏ `-p:DeployAutoCADBundle=false` khi build để cài tự động. Có thể đổi thư mục cài bằng `-p:ApplicationPluginsDir="..."`. Khi kiểm tra bằng `NETLOAD`, chọn `StairDrawer.dll` trong output và giữ `M_BTCT.pat` trong thư mục hỗ trợ hatch của AutoCAD.

### Debug bằng Visual Studio

Tạo file `StairDrawer.csproj.user` cục bộ (được Git bỏ qua):

```xml
<Project>
  <PropertyGroup>
    <AutoCADManagedDir>C:\Program Files\Autodesk\AutoCAD 2023</AutoCADManagedDir>
    <AutoCADExecutable>C:\Program Files\Autodesk\AutoCAD 2023\acad.exe</AutoCADExecutable>
  </PropertyGroup>
</Project>
```

Chọn **Debug | x64**, nhấn **F5**. Build sinh `start.scr` để nạp DLL Debug vào AutoCAD.

## Layer chính

| Layer | Nội dung |
| --- | --- |
| `ABC_A_NetThay` | Đường bao và phần nhìn thấy. |
| `ABC_A_Khuat` | Phần khuất trên mặt bằng. |
| `ABC_A_Netcat` | Ký hiệu cắt bậc. |
| `ABC_A_Anotation`, `ABC_A_Text` | Chỉ hướng và số bậc. |
| `STAIR-SECTION-TRACE`, `STAIR-SECTION-MARK` | Vết cắt A–A và ký hiệu. |
| `STAIR-SECTION-DIM`, `STAIR-SECTION-LEVEL` | Dim mặt cắt và cốt tầng, không sao chép vào hình trích chi tiết. |
| `STAIR-CONCRETE`, `STAIR-BRICK`, `STAIR-FINISH` | Kết cấu, gạch xây và hoàn thiện. |
| `STAIR-RAILING`, `STAIR-RAILING-GLASS` | Khung lan can và kính. |
| `STAIR-DETAIL-*` | Viền trích, dim, ghi chú và đường tim của chi tiết. |

## Cấu trúc mã nguồn

Chạy kiểm tra hình học không cần mở AutoCAD:

```powershell
dotnet run --project .\tests\StairDrawer.GeometryChecks\StairDrawer.GeometryChecks.csproj -c Release
```

Bộ kiểm tra gồm 144 trường hợp mặt bằng/mặt cắt và lan can, 384 trường hợp nhận diện vùng trích tự động, cùng 216 trường hợp kính–cốt sàn–dim mặt cắt (trong đó kiểm tra riêng 54 profile sập âm nhìn thấy). Các ca thay đổi loại thang, chiều dày đá, bề rộng bậc, góc xoay, tỷ lệ và hướng lật.

Render preview WPF từ cùng XAML và hình học, không cần mở AutoCAD:

```powershell
dotnet run --project .\tests\Preview\StairDrawer.PreviewChecks.csproj -c Release -p:Platform=x64 -- .\artifacts\section-preview
```

- `Commands/`: lệnh `STAIRDRAW`, `STAIRDETAIL` và luồng tương tác.
- `Initialization/`: khởi tạo plugin, ribbon TH Tools và icon vector.
- `Models/`: thông số thang, vết cắt, bậc chuyển hướng và hình học trung gian.
- `Geometry/`: dựng mặt bằng, mặt cắt, bậc chéo và đường bao riêng cho từng cấu kiện lan can.
- `Interaction/`: chọn vị trí và hướng vẽ thang.
- `Services/`: tạo đối tượng AutoCAD, hatch, chi tiết trích và kết nối Callout.
- `UI/`: cửa sổ cấu hình và preview thang.
- `Patterns/`: hatch `M_BTCT.pat` được đóng kèm.
- `docs/images/`: hình minh họa và icon cho README.
- `tests/`: kiểm tra hình học chạy độc lập, không được biên dịch vào DLL plugin.

Mặt cắt phục vụ triển khai bản vẽ cấu tạo; kích thước bản thang và cấu tạo chịu lực cần được kiểm tra theo thiết kế kết cấu của công trình.
