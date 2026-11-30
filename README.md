# StairDrawer

Plugin AutoCAD để vẽ mặt bằng, mặt cắt và trích chi tiết cầu thang thẳng, chữ L, chữ U; bổ sung đường dốc tiếp cận thẳng, chữ L/U hoặc theo đường dẫn. Giao diện WPF có preview, thông số cấu tạo, lan can và vết cắt A–A có thể điều chỉnh cho cầu thang.

![Preview mặt cắt thang chữ U và lan can kính](docs/images/stair-section-preview.png)

## Mở công cụ

Sau khi nạp plugin, mở **TH Tools → Cầu thang** trên ribbon hoặc nhập lệnh:

| Icon | Nút trên ribbon | Lệnh | Công dụng |
| --- | --- | --- | --- |
| ![Vẽ thang](docs/images/draw-stair.png) | **Vẽ thang** | `STAIRDRAW` | Mở giao diện vẽ mặt bằng hoặc mặt cắt. |
| ![Trích chi tiết](docs/images/extract-detail.png) | **Trích chi tiết** | `STAIRDETAIL` | Tự trích cả bậc thang và mũi bậc từ mặt cắt đã có. |
| — | **Đường dốc** | `RAMPDRAW` | Vẽ đường dốc tiếp cận thẳng, chữ L, chữ U hoặc theo đường dẫn. |

Ribbon dùng chung tab **TH Tools** với TPL (`TH_TOOLS_TAB`). StairDrawer tạo panel riêng **Cầu thang**, giữ nguyên panel của TPL, tự bổ sung lại khi đổi workspace và tránh tạo trùng nút. Có thể dùng StairDrawer độc lập khi chưa cài TPL. Icon vector có kích thước 16/32 px và nằm sẵn trong DLL.

## Chức năng

### Đường dốc tiếp cận

Chạy `RAMPDRAW` hoặc chọn **TH Tools → Cầu thang → Đường dốc**. Chọn **Thẳng**, **Chữ L**, **Chữ U** hoặc **Theo đường dẫn**; nhập chênh cao, độ dốc `1:N`, bề rộng thông thủy, chiều dài chiếu nghỉ, khe hai vế chữ U và chiều dày bản. Mặc định: chênh cao **600 mm**, dốc **1:12**, rộng **1500 mm**, chiếu nghỉ **1500 mm**, khe **200 mm**, bản **150 mm**.

- Mỗi lần chạy lệnh chỉ vẽ **một loại**: chọn **Mặt bằng** hoặc **Mặt cắt triển khai**. Preview tự chuyển theo loại đã chọn; lệnh ghi nhớ lựa chọn cho lần vẽ tiếp theo. Mặt cắt là **triển khai dọc theo tuyến**, gồm cả quãng đi qua chiếu nghỉ; không phải hình chiếu đứng chữ L/U.
- Dốc thẳng đi theo một trục, có chiếu đầu/cuối; tự thêm chiếu nghỉ dọc trục khi phần dốc vượt **9000 mm**.
- Chữ L/U có hai vế chính cùng chênh cao. Mỗi phần dốc dài quá **9000 mm** được chia thêm bằng chiếu nghỉ phẳng; tổng chiều dài phần dốc vẫn bằng chênh cao nhân mẫu số độ dốc.
- Mặt bằng có mũi tên đi lên, độ dốc, cao độ chiếu nghỉ và dim bề rộng thông thủy/chiều dài vế. Mặt cắt có bản BTCT hatch `M_BTCT`, dim thật cho từng đoạn, chiều dài tổng, chênh cao và tay vịn.
- Tay vịn hai bên, đường kính thể hiện **50 mm**, hai cao độ **700/900 mm**, kéo dài hai đầu **300 mm**; mặt cắt có gờ **100 mm** và trụ minh họa cách không quá **1200 mm** theo phương ngang.
- Kích thước giới hạn và tay vịn tham khảo mục 2.2.3–2.2.4 của [QCVN 10:2024/BXD](https://congbaocdn.chinhphu.vn/CongBaoCP/VanBan/2024/8/42501/51309-1-2024947-94806-2024-tt-bxd.pdf). Bản vẽ là hình học bố trí và mặt cắt minh họa; cấu tạo liên kết, kết cấu chịu lực, bề mặt chống trượt và không gian tiếp cận xung quanh cần thiết kế theo công trình.

Với **Theo đường dẫn**, vẽ sẵn `LINE` hoặc **lightweight polyline hở từ 2–64 đỉnh**, chỉ gồm đoạn thẳng và nằm trên mặt phẳng song song **WCS XY**. Sau khi bấm **Vẽ đường dốc**, chọn tuyến: **đầu LINE/đỉnh đầu polyline là chân dốc**, đầu cuối là đỉnh dốc; dùng `REVERSE` trước khi chọn nếu cần đổi chiều. Đường dẫn gốc được giữ nguyên. Các góc tuyến được dành chỗ cho chiếu nghỉ, hai đầu có chiếu vào/ra và đoạn dài được chia thêm chiếu nghỉ; độ dốc thực tính từ phần chiều dài còn lại, có thể thoải hơn `1:N` đã nhập. Nếu tuyến quá ngắn, có cung tròn, góc đổi hướng quá 135° hoặc các phần dốc/chiếu nghỉ chồng nhau, công cụ báo lỗi trước khi vẽ. Preview ở chế độ này là mẫu chữ L; tuyến thực được tính sau bước chọn trong AutoCAD.

Mặt bằng theo tuyến được đặt đúng WCS XY và cao độ Z của tuyến. Với mẫu thẳng/L/U, chọn điểm chèn/hướng của loại bản vẽ đã chọn; mặt cắt theo tuyến cũng yêu cầu điểm chèn/hướng. Lệnh chỉ hỏi vị trí của hình đang vẽ. Esc ở bất kỳ bước chọn nào sẽ hủy toàn bộ lần vẽ; hình được ghi trong **một transaction**, một lần Undo của command. Chế độ command modal chạy trên main thread; không dùng transaction khi đang hiện cửa sổ hoặc chờ chọn điểm. Build kiểm tra dùng `-p:DeployAutoCADBundle=false` để giữ nguyên bundle đã cài.

### Mặt bằng

- Thang thẳng, chữ L, chữ U; thang thẳng có tùy chọn thêm chiếu nghỉ.
- Thang chữ U có thể thêm vế giữa hai chiếu nghỉ và chia từng chiếu thành các bậc chéo theo số lượng nhập.
- Số bậc lẻ đặt vào từng bậc, tính cả bậc vế giữa và bậc chéo.
- Tùy chọn vẽ lan can; tay vịn có hai mép và hai đầu, bề rộng 50 mm, cạnh gần cách mép bậc 50 mm.
- Lan can mặt bằng thể hiện bằng đường bao liên tục như lan can sắt; không chia tấm kính, không vẽ phụ kiện và không có lựa chọn mẫu lan can ở chế độ mặt bằng.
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

Có thể nhập **chiều dày kính 6–40 mm** và **khe giữa tấm 5–50 mm**; mặc định 12 và 10 mm. Các lựa chọn cấu tạo chỉ áp dụng cho mặt cắt; mặt bằng luôn dùng đường bao lan can liên tục. Tay vịn kính và sắt nối qua chiếu nghỉ, vế giữa chữ U và chỗ quay chữ L; xử lý đường bao kim loại để giảm nét chồng tại mối nối.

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
- `Geometry/`: dựng mặt bằng, mặt cắt, bậc chéo và xử lý giao nhau của lan can.
- `Interaction/`: chọn vị trí và hướng vẽ thang.
- `Services/`: tạo đối tượng AutoCAD, hatch, chi tiết trích và kết nối Callout.
- `UI/`: cửa sổ cấu hình và preview thang.
- `Patterns/`: hatch `M_BTCT.pat` được đóng kèm.
- `docs/images/`: hình minh họa và icon cho README.
- `tests/`: kiểm tra hình học chạy độc lập, không được biên dịch vào DLL plugin.

Mặt cắt phục vụ triển khai bản vẽ cấu tạo; kích thước bản thang và cấu tạo chịu lực cần được kiểm tra theo thiết kế kết cấu của công trình.
