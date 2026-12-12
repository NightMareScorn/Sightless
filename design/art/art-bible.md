# Art Bible: SIGHTLESS

> **Status**: Draft
> **Owned By**: art-director
> **Last Updated**: 2026-11-01
> **Art Director Sign-Off (AD-ART-BIBLE)**: SKIPPED 2026-11-01 — solo mode

`/art-bible` writes these nine sections in this order and replaces each
section's `[To be designed]` line as that section is approved. A section still
holding its placeholder is incomplete; a later run fills only those.

## 1. Visual Identity Statement

**Quy tắc một dòng:** *Bóng tối là mặc định. Pixel nào sáng lên phải là thứ Disciple đã nghe, đã nhớ, hoặc buộc phải biết để sống.*

**Nguyên tắc 1: Sáng = biết**
- Độ sáng xếp theo mức chắc chắn: Disciple, HUD, Shrine > ô vừa dội 100% > gai, vực, cửa ≥ 70% > ô đã nhớ 45% > nền xa (Night) > Void.
- Kẻ địch không bao giờ sáng hơn Void, trừ lúc hiện 0.6 s khi bị Stagger hoặc trúng đòn.
- *Test:* phân vân vật nào sáng hơn → chọn vật Disciple **biết chắc hơn**, không chọn vật đẹp hơn.
- *Phục vụ:* "đánh mù và thắng bằng tai".

**Nguyên tắc 2: Khối thay nét (Tím sương)**
- Tách khỏi nền bằng sắc độ: không viền đen, không quầng sáng, sáng từ trên-trái.
- Từ Sekiro chỉ lấy dáng: đọc được ngay ở dạng bóng, vải nhiều lớp bay theo chuyển động, kiếm là hình rõ nhất.
- *Test:* phân vân thêm chi tiết hay giữ khối → giữ khối. Nhân vật nào không đọc được ở 51 px trên Void thì vẽ lại dáng.
- *Phục vụ:* đọc tư thế và đòn khi gần như không thấy gì.

**Nguyên tắc 3: Màu là luật, gỡ được**
- Echo cyan = âm thanh, Gold = an toàn/Perfect, Rust/Danger = địch/sát thương, nhóm màu của khu = không khí. Mỗi màu chỉ một nghĩa.
- Lớp Mind's Eye là lớp phủ riêng (White, Echo cyan). Gỡ một Vow thì mất đúng một màu, cảnh vẫn đọc được.
- *Test:* vật mới chưa có nghĩa → dùng nhóm màu của khu ở sắc độ thấp, không mượn màu đã mang nghĩa.
- *Phục vụ:* "mạnh lên bằng cách từ bỏ thị giác".

**Quyết định (2026-11-01):**
- Luật "không quầng sáng" áp cho cả sóng Echo: không bloom; sóng là vòng pixel Echo cyan, viền Echo pale.
- Tua kiếm Rust của Disciple được giữ làm ngoại lệ có chủ đích: chỉ vài pixel và luôn đi cùng khối Violet.

## 2. Mood & Atmosphere

Ánh sáng ở đây chủ yếu là "Echo hiện ra nhóm màu nào", không phải nguồn sáng thật. Sáng từ trên-trái, không quầng sáng, không bloom.

| Trạng thái | Cảm xúc | Ánh sáng / nhiệt | Descriptors | Năng lượng | Thứ mang mood |
|---|---|---|---|---|---|
| Prologue | Hoảng loạn, mất mát | Ấm, tương phản cao, đêm có lửa. Thấy toàn bộ cảnh | rực, hỗn loạn, khói, đỏ cam | Cao | Lửa Ember và khói Shadow. Đây là màn duy nhất không cần Echo |
| Ash Shrine hub | Tạm nghỉ, tưởng niệm | Ốc đảo vàng ấm giữa Void, tương phản thấp | tĩnh, ấm, thở | Rất thấp | Ánh Gold và chuông gió |
| Listening Hall | Tập trung, học | Trung tính lilac, sàn phẳng, đọc dễ | gọn, sạch, kỷ luật | Thấp–vừa | Sàn gỗ ngang ở Pale lilac, Straw Dummy |
| A1 Ash Courtyard | Tang tóc, ký ức nóng đã nguội | Ấm nhạt: Echo hiện Ash, Ember chỉ còn ở than | tro, gãy, âm ỉ | Vừa | Than Ember vài pixel trong khối Ash |
| A2 Mute Bamboo | Ngột ngạt, bị rình | Mát xanh, tương phản thấp, hướng nhìn đi xuống | dày, ẩm, kẽo kẹt, nghi ngờ | Vừa–cao | Thân tre dọc ở Bamboo dk, ngọn Bamboo lt |
| A3 Lampless Tower | Lạnh, cô độc, chóng mặt | Lạnh xanh, tương phản cao, mưa gió | thẳng đứng, ướt, gió lùa | Cao | Vệt mưa Rain chéo, khối Storm |
| B3 Sect Leader | Bi kịch, đối mặt | Lạnh nhất, mưa tăng theo phase, không có lớp Mind's Eye | trần trụi, nặng, tiếng sáo | Cực cao | Mái tháp chỉ hiện qua Echo, mật độ mưa tăng theo phase |
| Trúng đòn (0.3 s) | Choáng, điếc | Ô đã nhớ tụt về 25%, khung Danger 2 px quanh màn hình (không dùng vignette) | bóp nghẹt | Gián đoạn | Cả cảnh tối đi một bậc |
| Perfect | Sắc, thỏa mãn | Tia Gold, lưỡi kiếm White sáng 1 frame | sắc, kim loại | Đỉnh | Tia lửa Gold dạng pixel |
| Chết / hồi sinh | Lặng, làm lại | Mọi thứ về Void trừ Disciple; hồi sinh bằng vòng Echo 12 u | rỗng, tái sinh | Rơi về 0 | Vòng Echo đầu tiên |
| Menu / "Your ears" | Suy ngẫm | Nền Void, chữ White | trầm, rõ | Thấp | "Your ears" vẽ số liệu bằng sóng Echo cyan |
| Kết thúc "Sightless" | Thanh thản, làm chủ | Hết mưa, chỉ còn Echo + Violet | trống, sáng suốt | Thấp | Một vòng Echo chậm trên mái tháp |

## 3. Shape Language

**Ngữ pháp hình chung (Nguyên tắc 3, mỗi hình một nghĩa)**
- Tròn = âm thanh / thời gian / an toàn: vòng Echo, vòng Moment, chuông Shrine, icon Tea.
- Tam giác = nguy hiểm: gai, mũi Dart, vạt áo kẻ địch. Không dùng tam giác cho vật vô hại.
- Chữ nhật = thông tin / địa hình: HUD, ô nền.

**Nhân vật (Nguyên tắc 2: 51 px trên Void, không viền)**
- Disciple là hình chính: khối dọc, vải nhiều lớp cong bay về sau, lưỡi kiếm White là đường thẳng dài nhất. Đường cong chỉ dành cho Disciple và phe sư môn.
- Kẻ địch: góc cạnh, khối nặng hơn. Mỗi loại một dấu nhận riêng:

| Archetype | Dấu nhận duy nhất |
|---|---|
| Saber Bandit | Vai rộng khom, lưỡi saber cong |
| Spearman | Ngọn giáo ngang dài ≥ 2× bề ngang thân |
| Dart Thrower | Nhỏ, ngồi xổm, một tay giơ cao |
| Black Blade | Cao thẳng, bao đao dọc, vạt áo răng cưa |
| B1 Gatekeeper | Khối vuông to, hai vũ khí chéo nhau |
| B2 Huntress | Mảnh, dáng chéo, đậu trên cành |
| B3 Sect Leader | Áo dài giống dáng Disciple (cùng gốc môn phái), cây sáo ngang nhỏ |

**Môi trường**
- Hub: cân đối, có vòm tròn.
- Listening Hall: chữ nhật, các đường ngang.
- A1: xà ngang gãy, mái ngói răng cưa.
- A2: thân tre dọc dày tối thiểu 3 px (khối, không phải nét), các nền xếp bậc chéo đi xuống.
- A3: lưới dọc, cửa sổ chữ nhật, mưa chéo 1 px.

**UI**: thanh chữ nhật phẳng có 5 vạch, góc khuyết 1 px, không bo tròn, không bóng đổ.

**Hình chính và hình phụ**: Disciple và lưỡi kiếm mang nhiều chi tiết nhất và tương phản cao nhất. Địa hình có ít chi tiết hơn, nằm gọn trong dải màu của khu (Nguyên tắc 1).

## 4. Color System

Xây trên bảng màu đã chốt ở tài liệu kỹ thuật 5.1 (`Assets/_Project/Art/palette.png`), thêm 1 màu UI (Recovery).

**Màu chủ đạo và nghĩa**

| Màu | Nghĩa duy nhất |
|---|---|
| White #f4f2fa | Lưỡi kiếm, chữ UI, Form |
| Violet #81709a (dải Deep violet → Pale lilac) | Disciple, sư môn |
| Echo cyan #72c6d8 / Echo pale #c8f0f6 | Âm thanh: Echo, Moment, Direction |
| Gold #e8b54d | An toàn, Perfect: Shrine, Tea, tia lửa |
| Rust #8a3a3a | Kẻ địch, máu |
| Danger #e0554a | Gai, trúng đòn, máu thấp |
| Void #0b0a12 | Chưa biết |

**Nhiệt độ theo khu**
- Prologue: Ember, Danger, Shadow. Không dùng Gold, vì lửa không phải nơi an toàn.
- Hub: Gold trên nền Void.
- Listening Hall: dải lilac trung tính.
- A1: Ash + Ember, ấm nhạt.
- A2: dải Bamboo, mát.
- A3 và B3: Storm + Rain, lạnh.
- Kết thúc: chỉ còn Echo + dải Violet.
- Màu khu không lên quá Pale lilac về độ sáng, để Disciple luôn sáng nhất.

**UI**
- Thanh máu dùng Bamboo #5f8f5c, nền thanh dùng Shadow.
- **Recovery #e8913a** (màu thứ 25, chỉ dùng cho UI). Không dùng lại Ember, vì Ember đã mang nghĩa khu A1. Không dùng Gold, vì Gold là an toàn/Perfect.
- Phần Recovery vẽ bằng dither caro 50%, để đọc được mà không cần màu.
- Menu: con trỏ là khối White, không dùng Gold.

**Cặp màu dễ lẫn khi mù màu và cách bù**

| Cặp | Lỗi ở | Bù bằng |
|---|---|---|
| Bamboo HP / Recovery | Deutan, protan | Dither caro, Recovery sáng hơn 2 bậc, tiếng chuông khi lấy lại |
| Rust / Ink slate | Protan | Kẻ địch chỉ hiện 0.6 s, có 1 frame viền White bên trong; dáng góc cạnh; tiếng hiện diện |
| Echo cyan / Bamboo lt | Tritan | Echo luôn là vòng đang chuyển động, có viền Echo pale; tre đứng yên |
| Danger / Ember | Protan | Gai luôn là tam giác, có tiếng ngân; than chỉ là chấm vuông |
| Gold / Bamboo lt | Deutan | Shrine hình chuông, có tiếng chuông gió |

## 5. Character Design Direction

**Disciple: kiếm khách mù dùng vải và kiếm.** Dáng tạo bởi 3 thứ thò ra khỏi thân: lưỡi kiếm, đuôi tóc, vạt áo sau. Bỏ một thứ thì dáng vẫn phải đọc được.

**Phân biệt nhanh**

| Nhóm | Prologue (thấy rõ) | Form (bóng White) | Flash 0.6 s |
|---|---|---|---|
| Disciple | Dải Violet, đường cong | Luôn hiện đủ màu | — |
| Elder / Master | Áo dài chấm đất, tay áo rộng, khom, không vũ khí | — | — |
| Enemy | Shadow / Ink slate + mảng Rust, góc cạnh | Chỉ đọc bằng dấu nhận ở Section 3 | Dải màu enemy + viền White bên trong 1 frame |
| Sect Leader | Rig của Disciple, dải màu tụt 1 bậc, cầm sáo | — | — |

**Dải màu (tối → sáng)**
- Disciple: Ink slate → Deep violet → Violet → Lilac → Pale lilac (chỉ ở mép trên-trái). Da: Skin / Skin shade. Lưỡi kiếm White.
- Enemy: Night → Shadow → Ink slate → Ash, Rust làm vải/dấu nhận. Không bao giờ dùng Lilac trở lên. Lưỡi kiếm của enemy dùng Ash.
- Elder: Deep violet → Violet → Lilac, râu Pale lilac.
- Master (ART-05, chốt 2026-12-12): sprite riêng (`chr_master_idle`, `chr_master_talk`), áo trắng + xám. Đây là ngoại lệ của luật "White chỉ cho lưỡi kiếm": White được dùng cho áo Master.
- Sect Leader: dải của Disciple tụt 1 bậc (bỏ Pale lilac), thêm một mảng Rust, cầm sáo. Ở B3 không có Mind's Eye nên dáng và màu phải tự tách hắn khỏi Disciple.

**Biểu cảm:** học Sekiro ở dáng, không học ở mặt. Tư thế thấp, trọng tâm đổ về trước, vải chở chuyển động. Pose nào cũng phải đọc được khi tô đặc thành một màu.

**Chi tiết ở 640×360**
- Giữ: hướng nhìn, tay cầm kiếm (khối da 2×2), một nếp gấp lớn trên mỗi mảng áo (dạng khối Deep violet).
- Bỏ: ngón tay, mũi, miệng, nếp gấp nhỏ, hoa văn.
- Không vẽ mắt cho Disciple, Elder và Master (chốt 2026-12-12, ART-05): mặt chỉ là khối da và tóc.
- Enemy không có mặt: khăn che hoặc bóng tối.
- Mọi cụm pixel ≥ 2 px. Ngoại lệ duy nhất là mũi kiếm, tua kiếm.

**Luật idle (để duyệt ART-02)**
1. Cao 51 ±1 px, chân chạm hàng đáy, pivot Bottom (Unity: điểm giữa cạnh dưới).
2. Hai chân cách nhau ít nhất bằng bề ngang vai, một chân lên trước, gối hơi chùng.
3. Vai rộng hơn đầu ít nhất 2 px, đầu ≤ 1/5 chiều cao.
4. Chỉ lưỡi kiếm dùng White. Pale lilac chỉ nằm ở mép trên-trái.
5. Không nét 1 px nào dài quá 3 px (trừ lưỡi kiếm). Gốc đuôi tóc dày ≥ 2 px.
6. Vạt áo kết thúc bằng đường cong, không có mũi tam giác.
7. Mặt: không vẽ mắt (ART-05, thay luật mắt nhắm 2 px cũ).
8. Tua kiếm ≤ 4 px Rust, chạm khối Violet hoặc tay.
9. Sáu frame idle: chân đứng yên, chỉ vải, tóc và nhịp thở (1 px) chuyển động.
10. Đặt trên Void: mép ngoài phải có ít nhất 1 bậc sáng hơn Ink slate (ví dụ viền Deep violet trên tóc).

## 6. Environment Design Language

**Kiến trúc: môn phái võ lâm trên núi, khung cột-xà gỗ, mái ngói**
- Kiến trúc còn nguyên của sư môn (Prologue, Listening Hall) có mái cong vểnh, vì đường cong thuộc về phe sư môn (Section 3 áp cả cho kiến trúc).
- Khi bị tàn phá (A1), mái thành răng cưa và xà gãy, tức là mất đường cong.
- Hub: vòm tròn (cổng trăng).
- A3: tháp không đèn, lưới dọc, cửa sổ chữ nhật.
- A2: không có kiến trúc, chỉ có lan can và cầu dây đứt.

**Bề mặt: khối sắc độ phẳng, không dither**
- Mỗi tile tối đa 3 sắc độ trong dải màu của khu. Mặt đi được có dải sáng hơn 1 bậc, dày 2 px, ở phía trên.
  - Ngoại lệ: tileset sân môn phái ART-06 (`tile_courtyard_*`, Prologue và A1) dùng 4 sắc độ: Ink slate, Ash, Shadow, cộng Night ở khe đá và đường viền trong mép (Ember chỉ là đốm than trên ô tro). Người dùng chấp nhận 2026-12-11.
- Lý do bỏ dither:
  - Ô fade 100% → 45% thì dither nhấp nháy.
  - Dither đã mang nghĩa Recovery (Section 4).
  - Với camera pixel-perfect, dither thành nhiễu.

**Mật độ prop (một màn rộng 20 ô)**

| Loại vùng | Prop |
|---|---|
| Arena / combat | 0–1 |
| Traversal | 2–3 |
| Listening Hall | 1–2 (Straw Dummy, giá binh khí) |
| Hub | 4–6, tập trung quanh Shrine |

**Cảnh nền chìm vào nền:** vật trang trí và cảnh nền (cột, dây treo, xà không đứng được…) phải tối và ít chi tiết hơn mặt đi, đọc như phông, không trông như vật cản hay chỗ đứng. Chúng nằm trên lớp Decor không collider, vẽ sau Ground / OneWay và trước mọi nhân vật. Người dùng nhấn mạnh 2026-12-11.

**Luật dựng màn: xà phải có đỡ.** Mỗi xà (OneWay) dài 3 hoặc 5 ô và có một trong hai kiểu đỡ:
- một cột ở ô giữa, đứng trên mặt đất (COLUMN_HEAD chồng lên ô giữa của xà, COLUMN_SHAFT, COLUMN_FOOT ngay trên mặt đất);
- hai dây treo ở hai đầu, từ khối đá phía trên (ROPE_HOOK, ROPE, ROPE_KNOT).

Ví dụ: sảnh Prologue nhịp 7 có 2 xà 5 ô, cột ở x 168 và x 179; khoảng giữa bỏ trống là chỗ mái đã sập.

**Chừa chỗ cho dáng nhân vật:** dải 2 ô (64 px) ngay trên mặt đi được không có prop sáng hơn Shadow. Background không lên quá Night/Shadow, cộng màu tối nhất của khu.

**Kể chuyện qua Echo**
- Chuyện nằm ở **hình**, không ở màu. Prop phải nhận ra được khi chỉ còn một sắc độ 45%.
- Đặt prop cách mặt đi ≤ 3 ô, nơi Echo chắc chắn quét tới.
- Các mốc nối nhau: Straw Dummy của Listening Hall xuất hiện lại cháy dở ở A1; chuông vỡ, giá kiếm đổ.
- Than Ember là pixel ấm duy nhất ở A1.
- Gai, vực, cửa luôn sáng hơn prop.

## 7. UI/HUD Visual Direction

**HUD ở screen-space, không diegetic**
- Thế giới tối và chỉ hiện ra qua Echo; HUD nằm trong cảnh sẽ mất theo Echo. Vì vậy HUD là lớp màn hình cố định ở góc trên-trái, cách mép ≥ 8 px, thuộc bậc sáng cao nhất (Nguyên tắc 1).
- HUD chỉ có HP bar và Tea × N. Thông tin còn lại do âm thanh mang.
- Mind's Eye là lớp phủ riêng, gắn vào thế giới. Nó không phải HUD.
- Khi HP ≤ 20%, phần máu đổi từ Bamboo sang Danger và giữ nguyên màu, không nhấp nháy.
- HUD đứng yên khi combat và **không bao giờ rung**, kể cả khi màn hình rung. Rung màn hình (nếu có) chỉ áp cho lớp thế giới; quy tắc thuộc GD-07 (camera).

**Typography**
- Một font pixel, một độ đậm. Không bold giả, không viền chữ, không bóng chữ.
- Bậc chữ chỉ phóng to theo số nguyên: tiêu đề ×2, còn lại ×1.
- Cỡ tối thiểu ở 640×360: chữ hoa cao 7 px, x-height ≥ 5 px, dòng cách nhau 10–11 px.
- Chữ chính dùng White (~17.7:1 trên Void). Chữ phụ và mục bị tắt dùng **màu xám UI riêng: Mist grey #a4a3ac (màu 26, chỉ dùng cho UI; 7.9:1 trên Void, 5.6:1 trên Shadow)**.
- Tiêu chí chọn font: OFL hoặc CC0, cho dùng thương mại; đủ Latin cơ bản và dấu câu; chữ số rộng bằng nhau (cho số ms ở "Your ears"); phân biệt rõ 1/l/I và 0/O; glyph đúng lưới pixel, không anti-alias; dòng 12 từ ≤ 400 px. Font cụ thể chưa chọn: thử 2–3 ứng viên ở 640×360 ×2.

**Icon**
- Icon thường lưới 9×9; key icon (gợi ý phím) 11×11. Tối đa 2 sắc độ, nằm trên miếng nền Shadow, không viền.
- Theo ngữ pháp hình ở Section 3: Tea tròn màu Gold; key icon là phím chữ nhật có ký tự White, không dùng Gold, đổi theo thiết bị đang dùng.
- Bộ glyph gamepad và bàn phím dùng cùng khung.

**HP bar và Recovery**
- Recovery vẽ dither caro 50% và có **1 vạch White dọc** ngăn giữa phần Bamboo và phần Recovery, để ranh giới đọc được mà không cần màu (dither trên Shadow có độ sáng gần bằng Bamboo).

**Animation**

| Thứ chuyển động | Cách chuyển động |
|---|---|
| Con trỏ | Nhảy thẳng sang mục mới, không tween |
| Phần Recovery | Co lại theo bậc 1 px |
| Tea khi dùng | 2 frame |
| Chữ dialogue | Hiện từng chữ ~40 chars/s |
| Bảng menu | Cắt thẳng hoặc wipe 2 frame |

- Không bao giờ chuyển động: vị trí HUD, khung thanh, 5 vạch. Không easing, không nảy scale, không rung HUD.

**Con trỏ và focus**
- Con trỏ là khối White; chữ trong ô đang chọn đổi sang Void.
- Mục bị tắt phân biệt bằng ký hiệu, không chỉ bằng màu. Khi dùng gamepad chỉ có một focus.

**Khung Danger khi trúng đòn**
- Bật tối đa 3 lần mỗi giây; có tùy chọn tắt trong Settings.
- Không dùng khung Danger cố định cho máu thấp (sẽ trùng nghĩa với "trúng đòn").

**Mind's Eye**
- Form: bóng White đặc một tông, không chi tiết bên trong. Khác flash 0.6 s của enemy (flash có dải màu kèm viền White).
- Moment: vòng pixel Echo cyan dày 1 px, viền Echo pale, co theo bán kính nguyên.
- Direction: dải Echo cyan rộng 2 px, lùi vào trong mép màn hình 4 px (không trùng khung Danger), đặt ngang độ cao của mối đe dọa, không gradient, dừng trước vùng HUD.

**Dialogue box (9-slice)**
- Sprite 9×9, viền 3 px, nền Void đặc. Mép trên-trái sáng hơn một bậc (Night), góc khuyết 1 px.
- Hộp đặt ở đáy màn hình, cách mép 16 px, không có chân dung.
- Tên người nói dùng màu xám UI; key icon nằm cuối dòng.

**Còn mở:** tiếng tim đập khi HP ≤ 20% có thể che cue âm thanh của đòn — cần audio-director kiểm tra khi làm AUD-05.

## 8. Asset Standards

**Định dạng và đặt tên**
- Sprite và tile: PNG 32-bit RGBA, alpha chỉ hai mức 0 hoặc 255 (không bán trong suốt).
- Tên sheet: `[loại]_[tên]_[hành động].png`, viết thường, snake_case, **không có số trên tên sheet** (ví dụ `chr_disciple_idle.png`). Unity tự đặt tên frame `_0…_n` khi cắt.
  - Tiền tố: `chr_` (Disciple, NPC), `enm_` (enemy), `boss_`, `tile_`, `prop_` (đạo cụ), `bg_`, `ui_`, `vfx_`.
  - Mỗi animation là một sprite sheet nằm ngang (Sprite Mode Multiple), frame xếp sát nhau, không padding.
- Quy trình tile / sprite thật (chốt 2026-12-12, ART-05; thay quy trình 2026-12-10):
  1. Claude dựng khung mẫu: lưới ô nền trắng, viền hồng, mỗi ô là một frame. Claude viết prompt Nano Banana (Gemini).
  2. Người dùng gen ảnh trên khung đó bằng Gemini.
  3. Claude cắt ảnh về cỡ game (frame 64×64 cho chr_/enm_, 32 px cho vfx_), xuất sheet nằm ngang đúng tên file.
  4. Claude không sửa pixel trên ảnh, trừ khi người dùng yêu cầu. Người dùng duyệt bản xem trước rồi chốt.
- File nguồn là PNG cỡ thật, kèm file gốc của app vẽ nếu có, để ngoài repo trong folder thiết kế. Chỉ PNG đã chốt được chép vào `Assets/`.
- Script Python (`tools/art/`) chỉ còn dùng cho placeholder và greybox. Với các asset này, PNG là kết quả xuất ra, không vẽ sửa tay trên PNG.

**Kích thước theo loại asset**

| Loại | Kích thước |
|---|---|
| Character, enemy | Frame 64×64, nhân vật cao 51 px |
| Boss | Frame 96×96 (B1). Các boss khác ≤ 96×96 |
| Tile | 32×32 |
| Background | 640×360. Lớp parallax rộng hơn và lặp được theo chiều ngang |
| UI icon | 9×9; key icon 11×11 (Section 7) |
| VFX | Frame 32, 64 hoặc 128 px vuông. Echo ring vẽ bằng shader, không làm sprite |

**Tốc độ animation (gợi ý; timing chiến đấu theo GDD)**
- Idle và thở: 8 fps. Run, roll: 12 fps.
- Strike, parry, counter: 12–15 fps; frame tell và frame trúng đòn giữ lâu hơn (2–3 nhịp).
- Không tween hay nội suy giữa các frame. Chỉ dùng số nguyên pixel.

**Thay cho LOD:** pixel art không có LOD. Mỗi sprite phải đọc được ở 3 mức: (1) kích thước gốc 1×; (2) tô đặc một màu (Form); (3) chỉ còn một sắc độ ở 45%. Camera pixel-perfect 640×360, chỉ phóng theo bội số nguyên.

**Xuất file:** không resample, không làm mượt cạnh, không giảm độ chính xác màu. Pivot và kích thước khung do `PixelArtImportPostprocessor` cố định theo tiền tố file, không chỉnh tay trong Unity. Trong sheet `tile_`, ô trong suốt hoàn toàn không tạo sprite. Sheet `prop_` / `vfx_` cắt frame rộng 32 px, cao bằng ảnh, pivot Center (riêng `vfx_fire_loop` pivot Bottom); ảnh có chiều rộng không chia hết 32 (vd `prop_beam_burnt` 95×12) giữ một sprite.

**Thiết lập Unity (Unity 6000.5.10f1, URP 2D)**

| Thiết lập | Giá trị | Nguồn |
|---|---|---|
| Import sprite/tile | Filter Point, Compression None, Mip Maps tắt, Wrap Clamp, sRGB bật (mask R8 tắt sRGB), Read/Write tắt | Đề xuất — NOT SOURCEABLE (reference không có importer) |
| Texture dùng cho Particle System Shape | Bắt buộc bật Read/Write, nếu không build fail | `docs/engine-reference/unity/breaking-changes.md` "6.4 → 6.5" |
| Sprite Atlas | 2048, padding 2 px, tắt Rotation và Tight Packing | Đề xuất — NOT SOURCEABLE |
| Tilemap | Chunk mode, 1 material Echo mỗi tilemap | Đề xuất — NOT SOURCEABLE |
| Material | Mọi sprite dùng Sprite-Unlit; **không dùng Light2D** (sáng đã tô sẵn bằng sắc độ). Global Light 2D trong Bootstrap gỡ ở task dev sau | Quyết định 2026-11-01 |
| Pass tùy biến (Echo, Mind's Eye) | Chỉ Render Graph (`RecordRenderGraph`), không còn Compatibility Mode | breaking-changes.md "6.3 → 6.4"; deprecated-apis.md "6.3 → 6.5" |
| Tham số theo renderer | `SetShaderUserValue` trên TilemapRenderer/SpriteRenderer | current-best-practices.md "2D and URP" |
| Batching | SRP Batcher; dynamic batching deprecated ở 6.5 | deprecated-apis.md "6.3 → 6.5" |
| Bloom | Không thêm Bloom override vào Volume | rendering.md "Volume System" |

**Ngân sách (chốt 2026-11-01):** texture ≤ 64 MB, ≤ 100 batch mỗi frame. Ước tính MVP ~20–25 MB (276 frame 64² ≈ 8 MB sau atlas, 200 tile ≈ 0.8 MB, nền + parallax ≈ 9.2 MB, UI + VFX ≈ 4 MB). Atlas 4096 RGBA32 tốn 64 MB, nên frame > 96 px hoặc nền dài hơn màn hình phải được duyệt riêng.

**Kiểm tra palette (script tự động, đặt ở `tools/`)**
- Mọi pixel có alpha 255 phải trùng chính xác RGB của một màu trong `palette.png`.
- Recovery #e8913a (màu 25) và Mist grey #a4a3ac (màu 26) chỉ được xuất hiện trong `UI/`.
- Theo Section 5: enemy không dùng Lilac trở lên; White chỉ cho lưỡi kiếm, chữ UI, Form và áo Master; Prologue không dùng Gold.

**Checklist trước khi import**
1. Tên file và thư mục đúng quy ước.
2. Kích thước khung đúng bảng trên. Chân chạm hàng đáy, pivot Bottom (Unity: điểm giữa cạnh dưới).
3. Script kiểm tra palette báo 0 lỗi.
4. Không viền đen, không quầng sáng, sáng từ trên-trái.
5. Mọi cụm pixel ≥ 2 px, trừ các ngoại lệ ở Section 5.
6. Đặt trên Void vẫn đọc được: mép ngoài sáng hơn Ink slate.
7. Qua cả 3 mức đọc ở mục "Thay cho LOD".
8. Tile có tối đa 3 sắc độ (ngoại lệ ART-06 ở Section 6), không dither. Mặt đi được có dải sáng dày 2 px ở trên.
9. Asset tải về nằm trong `Assets/ThirdParty/` và đã ghi credit.

**Ghi chú cho Dev:** enemy ẩn thì tắt `SpriteRenderer.enabled`, không chỉ đặt alpha = 0 (alpha 0 vẫn tốn draw call và overdraw). Đây là suy luận của technical-artist, reference không ghi.

## 9. Reference Direction

Mỗi tham khảo chỉ đóng góp một phần: hình khối (ảnh Tím sương), dáng nhân vật (Sekiro), cách thấy (nhóm Echo), màu theo khu (Hero). Không có hai dòng nào trùng hướng.

| Tham khảo | Lấy gì | Tránh gì |
|---|---|---|
| **Ảnh tham khảo phong cách của người dùng ("Tím sương")** | Tách nhân vật khỏi nền bằng sắc độ trong một dải màu, không có nét viền. Mỗi mảng áo dùng 3–4 bậc Violet, sáng từ trên-trái. Lưỡi kiếm White là đường thẳng dài nhất. Vạt áo bay thành khối cong. | Không lấy lại pose, cách cầm hai kiếm hay bố cục nhân vật. Không lấy nền lilac sáng: ở đây nền là Void, và màu khu không sáng quá Pale lilac. |
| **Sekiro: Shadows Die Twice** | Chỉ lấy dáng: tư thế thấp, trọng tâm đổ về trước, vải nhiều lớp chở chuyển động, kiếm là hình rõ nhất. Pose tô đặc một màu vẫn phải đọc được. | Không lấy mặt, chất liệu, giáp, độ chi tiết. Không lấy tông đất/máu của Sekiro. Không có cánh tay giả hay bộ phận nào nhận ra ngay là của Sekiro. |
| **Perception, Dark Echo, Scanner Sombre, Metroid: Samus Returns (Scan Pulse)** | Mặc định là tối. Thế giới hiện ra theo vòng tỏa từ nguồn âm, rồi để lại dấu nhớ (ô đã nhớ ở 45%). Vòng là pixel Echo cyan, viền Echo pale, bán kính tăng theo số nguyên. | Không bloom, không quầng sáng. Không dùng đám điểm (point cloud) như Scanner Sombre, không dùng đường vector mảnh như Dark Echo. Vòng Echo không phủ lên HUD. |
| **Hero (2002, đạo diễn Trương Nghệ Mưu)** | Mỗi chương một màu chủ đạo: màu báo cho người xem biết mình đang ở hồi nào. Áp vào đây thành mỗi khu một nhóm màu (Ash/Ember, Bamboo, Storm/Rain). | Không tô cả khung hình một màu bão hòa. Màu khu chỉ hiện qua Echo và nằm dưới Disciple về độ sáng. Không lấy cảnh lụa bay hay trang phục cầu kỳ. |

Dead Cells chỉ là tham khảo game feel (di chuyển, mô hình HP/flask), không phải tham khảo hình ảnh: cái nhìn rực, nhiều glow của nó trái với luật "không quầng sáng".
