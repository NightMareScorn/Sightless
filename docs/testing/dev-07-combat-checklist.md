# Checklist chơi thử DEV-07 (CombatSandbox)

Checklist chơi thử cho DEV-07: Strike, Counter, cửa sổ gây sát thương, Spearman, Dart Thrower, tầm đòn, lượt tấn công theo khối. Cột ✓/✗ là kết quả của lần chơi thử cuối (09/12/2026); tất cả đều ✓.

Chuẩn bị: mở `Assets/_Project/Scenes/Sandbox/CombatSandbox.unity`, Play. Đeo tai nghe. Phím: A/D quay/đi, chuột trái hoặc J = Strike, chuột phải hoặc K = Parry, Shift trái = Dodge, F1 = nhắm mắt, **F2 = ép lần trả lời đúng tiếp theo thành Partial** (S1).
Lúc vào chỉ có Saber (trái, **−1.8**). **1/2/3** bật/tắt Saber / Spearman (**+2.5**) / Dart Thrower (**−8**) (bật = đủ máu), **0** = sinh lại tất cả. (Đổi vị trí ở S3b/S5 để địch còn đánh tới.)
Readout góc trên trái: mỗi địch một dòng (HP, cửa sổ, thời gian còn lại, Counter, REVEALED), dòng Strike, và log. Khi F2 đang bật có dòng `F2 ARMED`.
Khi chém có **khối màu trước mặt** (S1): mờ = Startup/Recovery, vàng = Active, xanh lơ = Active của Counter.

Nhánh đã qua 4 vòng chơi thử, mỗi vòng có một đợt sửa. Dòng nào ghi *(làm lại, X)* hoặc *(đổi, X)* là dòng được test lại sau đợt sửa X, còn ghi chú của lần chơi trước giữ trong ngoặc "(cũ: …)". Các mục I, J, K, L là dòng mới của từng đợt sửa:

| Đợt | Mã sửa | Mục dòng mới |
| --- | --- | --- |
| 1 | S1–S8 | I |
| 2 | T1–T7 | J |
| 3 | U1–U4 | K |
| 4 | V1–V3 | L |

Console ghi dòng `[Turns] … attacks, Tell 1 in … s. Turns: [...] → k/n` mỗi khi một lượt được giao, và dòng Stagger ghi `Next turn: …`.
Mỗi dòng: **làm gì** → **mong đợi**. Đánh dấu ✓ / ✗ và ghi chú.

### A. Strike của người chơi

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| A1 | Đứng yên, bấm Strike 1 lần | Dòng Strike: `Combo 1 4/3/10`, Startup → Active → Recovery → idle; console `[PlayerStrike] Combo 1` | ✓ |
| A2 | Bấm Strike đều tay, mỗi lần ngay khi nhát trước hết | Combo 1 → 2 → 3 → lại 1 | ✓ |
| A3 | Bấm 1 lần, đợi hơn 0.3 s sau khi hết, bấm lại | Vẫn là Combo 1 | ✓ |
| A4 | Bấm Strike 2 lần thật nhanh | Lần 2 được đệm: nhát 2 ra ngay khi nhát 1 hết, không mất lần bấm | ✓ |
| A5 | *(đổi, V3)* Giữ D rồi bấm Strike trên mặt đất | Đứng lại, không quay mặt, Space không nhảy **trong Startup và Active**; tới Recovery thì đi tiếp ngay vì D đang giữ (xem L6) (cũ: ✓, lúc đó đứng tới hết Recovery) | ✓ |
| A6 | Nhảy lên, bấm Strike trên không | Dòng Strike: `Air 4/3/8`; vẫn bay/rơi bình thường | ✓ |
| A7 | *(làm lại, T1)* Bấm Strike rồi Shift **ngay** (còn khối mờ đầu = Startup, khối vàng chưa hiện) | Nhát chém bị **hủy**: khối vàng **không** hiện, roll ngay; không sát thương, không tiếng connect/guarded. Trong lúc roll không có khối nào (cũ, S1: "main vừa roll vừa chém => Vô lí") | ✓ |
| A8 | *(làm lại, T1)* Bấm Strike, đợi khối vàng tắt (đang khối mờ = Recovery) rồi Shift | Khối mờ biến mất ngay lúc roll, Recovery bị hủy; trong lúc roll không có khối nào (cũ, S1: "Tương tự A7") | ✓ |
| A9 | Quay trái/phải (A/D) rồi Strike vào Saber phía trước / phía sau | Chỉ trúng khi quay mặt về phía Saber (trong ~1.5 u); không ngắm bằng chuột | ✓ |

### B. Cửa sổ gây sát thương (Saber, 40 HP)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| B1 | Đứng ở chỗ sinh ra (Saber cách 1.8 u), quay mặt về nó, Strike lúc nó không bị gì | Log `guarded (0)`; HP vẫn 40; không bị phạt; nghe tiếng "đỡ" tạm (S7) | ✓ (trước S7) |
| B2 | Parry Perfect nhát 1 của combo 2 nhát | Saber `STAGGER 1.00 s (Counter ready) REVEALED`, thân trắng; nhát 2 **không** tới (không có Tell 2 thứ hai) | ✓ |
| B3 | Ngay sau B2, Strike 1 lần rồi Strike tiếp | Nhát đầu: `35 dmg COUNTER`, dòng Strike có `i-frames`; nhát sau: `10 dmg in Staggered` → Saber chết (`is down`), biến mất, không còn Tell | ✓ |
| B4 | *(làm lại, S1)* Bấm **F2** rồi Parry đúng lúc nhát cuối (nhát 2 của combo 2 nhát; nhát 1 cứ để trúng hoặc Parry bằng F2 như B6) | Log `PARTIAL`; `OPEN 0.60 s`, thân **không** trắng; readout hết dòng `F2 ARMED` | ✓ |
| B5 | *(làm lại, T4)* Ngay sau B4, bấm Strike liên tục | **Thường chỉ kịp 1 nhát** (10) trước khi Hở 0.6 s hết; nhát sau `guarded (0)`. Đúng ý: Hở 0.6 s giữ nguyên, Partial cố ý thưởng ít (T4). Cần thêm lượt để hạ (cũ: "Không chém kịp nhát thứ 2, vì Saber vào tư thế guarded") | ✓ |
| B6 | *(làm lại, S1)* Bấm **F2** rồi Parry đúng lúc nhát 1 (nhát giữa) | `PARTIAL`; không mở cửa sổ nào; nhát 2 vẫn tới; Strike → `guarded (0)` | ✓ |
| B7 | Để Saber chém trúng (không bấm) | Không cửa sổ nào; log `hit the player for 20` | ✓ |
| B8 | Perfect rồi chém trong lúc Stagger; rồi (B4) chém trong lúc Hở | Thân trắng **chỉ** khi Stagger (GDD 4.1: Stagger làm lộ địch). Chém trúng lúc Hở thì thân giữ màu thường, không trắng, không nháy — tức là "bị chém" không làm lộ địch, chỉ Stagger mới làm | ✓ |
| B9 | Perfect | Không có khựng hình (hit-stop) | ✓ |

### C. Máu địch

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| C1 | Xem readout lúc vào và sau khi bật 2, 3 | Saber 40/40, Spearman 50/50, Dart Thrower 25/25 | ✓ |
| C2 | Giết một địch đang có Tell chờ (= đã nghe Tell 1 của nó, đòn chưa tới) | Không còn Tell/âm nào của nó phát tiếp, không bị trúng đòn từ nó | ✓ (cũ: "sau khi giết địch xong thì nó ko còn làm gì nữa") |
| C3 | Bấm 1 tắt Saber, bấm 1 lần nữa | Sinh lại đủ 40 máu, nhịp bắt đầu lại sau ~2 s | ✓ |
| C4 | Bị trúng đòn bất kỳ | Console vẫn log "hit the player for X" (sự kiện cho DEV-08) | ✓ |

### D. Spearman (bấm 2, phải, +2.5)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| D1 | Nghe Tell 1 (xoay thương) và Tell 2 (đâm), bên phải | Tell 2 đúng lúc bấm Dodge cho Perfect; cao độ hơi khác mỗi lần (±3%) | ✓ |
| D2 | Đứng yên trên đất, quay mặt về Spearman (không giữ A/D), Dodge Perfect | Roll **xuyên qua** và ra sau lưng Spearman (sang bên phải nó); `sfx_dodge_spear`; Spearman `STAGGER 1.00 s`, thân trắng; giáo giả vẫn chĩa về bên trái (quay lưng về phía bạn) | ✓ |
| D3 | *(làm lại, S3)* Như D2 nhưng quay **lưng** về Spearman (hoặc giữ A ra xa) khi Dodge | Roll **ra xa** theo hướng thường (không kéo). Ngay chỗ sinh ra (cách 2.5 u) roll ra xa 4 u: nếu bấm sớm trong cửa sổ thì lúc T đã ngoài 3 u → log `out of reach (miss)`, không Stagger; bấm sát T thì vẫn Perfect + Stagger | ✓ |
| D3b | *(mới, S3)* Đi ra xa hơn 4 u (x > 6.5 hoặc x < −1.5), quay mặt về Spearman, Dodge Perfect | Roll thường 4 u, không bị kéo xuyên; Perfect + Stagger nếu lúc T còn trong 3 u tầm thương, không thì `miss` | ✓ |
| D4 | Sau D2: bấm D/A quay lại phía Spearman rồi Strike trong 1 s | `35 dmg COUNTER`. Ghi cảm giác: có kịp quay lại không? (sau khi roll xuyên, người chơi quay mặt ra xa Spearman) | ✓ và kịp quay lại |
| D5 | Dodge **Partial** (F2 rồi Dodge đúng lúc) | `sfx_dodge_spear`; `OPEN 0.60 s`, không trắng; roll thường 4 u | ✓ (trước F2) |
| D6 | Parry hoặc Strike vào đòn đâm | Bị trúng (`WrongResponse`) | ✓ |
| D7 | Nhảy lên, Dodge Perfect trên không | Spearman Stagger, nhưng air-dash bình thường (không bị kéo ra sau lưng) | ✓ |
| D8 | *(làm lại, S2)* Dodge một lần, rồi Dodge lần nữa đúng nhịp Tell 2 khi đang roll hoặc đang hồi (≤ 0.35 s sau khi roll xong) | **Không tính**: không roll, không âm, console `Dodge pressed while it cannot start ... not counted`; đòn tới → `HIT (Unanswered)` | ✓ |
| D9 | Hạ Spearman: Perfect + Counter 35 + 2 Strike (hoặc 2 lượt) | Chết ở 50 sát thương | ✓ |

### E. Dart Thrower (bấm 3, trái, −8)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| E1 | *(làm lại, S4/S5)* Nghe Tell 1 (chùm chìa khóa) và Tell 2 (mũi tên tụt cao độ), bên trái, nhỏ hơn (xa) nhưng **vẫn sáng, không đục**; thử cả lúc đứng ở x = 0 (cách 8 u, chắc chắn trong tầm ném 10 u) | Cao độ **giống hệt** mỗi lần; ở xa vẫn nghe rõ (low-pass không xuống dưới 10 kHz, chỉ nhỏ đi tối đa ~−10 dB) | ✓ |
| E2 | Quay mặt về trái, Strike đúng đỉnh Tell 2 | Perfect: `sfx_darts_cut_b` (3 tiếng va), ~0.1 s sau `sfx_darts_return` trượt từ giữa sang trái; ô vuông nhỏ bay về tên ném | ✓, dựa vào hình ảnh để Strike Perfect |
| E3 | Ngay sau E2, xem readout lúc ám khí tới (~0.43 s sau khi bấm) | Đúng lúc tới nơi mới mất 15 HP (25 → 10), `STAGGER 1.00 s`, thân trắng, có `sfx_stagger`. Trước lúc đó HP vẫn 25 | ✓ |
| E4 | Lặp E2 lần nữa | Hạ sau 2 lần Perfect | ✓ |
| E5 | Strike Partial (F2 rồi Strike đúng lúc) | `sfx_darts_cut_a`, không bay ngược, HP không đổi | ✓ (trước F2) |
| E6 | Strike quay mặt sang phải | Bị trúng (`WrongSide`) | ✓ |
| E7 | Parry hoặc Dodge vào Darts | Bị trúng (`WrongResponse`) | ✓ |
| E8 | Strike Perfect rồi bấm 3 tắt tên ném ngay khi ám khí đang bay | Không ai mất máu; âm return đang kêu thì kêu nốt; console "reflected darts do nothing" | ✓ |
| E9 | Strike muộn sau đỉnh Tell 2 khoảng 1–2 frame | Vẫn Perfect (dung sai trễ 33 ms); không bị cộng 4 frame Startup | ✓ |

### F. Tiếng Stagger

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| F1 | Perfect Saber vài lần liên tiếp | `sfx_stagger_a` / `_b` xen nhau, không lặp liền một bản; nghe ở **bên trái** | ✓ |
| F2 | Perfect Spearman | Tiếng Stagger ở bên phải (vị trí Spearman lúc đó) | ✓ |
| F3 | Perfect Darts | Tiếng Stagger phát **lúc ám khí tới**, không phải lúc chém; bên trái, xa | ✓ |
| F4 | Mọi Stagger | Không có tiếng "boong" | ✓ |

### Nhắm mắt (F1), tai nghe

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| H1 | *(làm lại, S7)* F1, chỉ Saber: chơi 1 phút chỉ bằng tai | Phân biệt được Perfect (clang+ring) / Partial (clack) / bị trúng (`sfx_hit_taken_ph`, giữa, to) / Stagger (rên) / chém trúng địch (`sfx_strike_connect_ph`) / chém bị đỡ (`sfx_strike_guarded_ph`) | ✓ |
| H2 | F1, Perfect Saber | Khối trắng hiện đúng chỗ Saber trong 1 s rồi tắt | ✓ |
| H3 | *(làm lại, S7)* F1, Strike vào Hở / Stagger / lúc địch không bị gì | Tiếng vung, rồi: trúng (Hở/Stagger/Counter) → `connect`; ngoài cửa sổ → `guarded`; chém gió → chỉ tiếng vung. Hai tiếng tạm nghe từ phía địch | ✓ |
| H4 | F1, bật Spearman: Dodge theo tai | Phân biệt Tell Spear với Saber; nghe `sfx_dodge_spear` khi né thành công | ✓ |
| H5 | F1, bật Dart Thrower: Strike theo tai | Nghe rõ hướng trái và xa; âm return trượt sang trái | ✓ |
| H6 | *(làm lại, U1)* F1, bật cả 3 (bấm 2, 3), đứng ở x = 0, chơi vài phút | Mỗi lúc chỉ **một** địch ra đòn. Đòn đến theo **khối 5 lượt**: 2 địch đánh **2 lượt liền**, 1 địch đánh 1 lượt, thứ tự ngẫu nhiên (vd. Spear Spear, Saber, Darts Darts); không bao giờ 3 lượt liền. Lượt tới **nhanh hơn** trước: Tell 1 của đòn sau đến 0.8 s sau nhát cuối đòn trước (+0–0.4 s khi đổi địch), không chờ nhịp 4 s riêng. Ghi lại: còn dễ đoán không, có quá dồn không (cũ, T3: "✗, không thay đổi được gì cả. Yêu cầu làm lại phần random đòn đánh này vì nó vẫn theo dạng tuần tự"; cũ, S6: "việc tuần tự 3 kẻ địch ra đòn thì dễ đoán quá") | ✓ |

### G. Giữ nguyên (hồi quy)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| G1 | Bấm Parry liên tục | Perfect khó hơn (cửa sổ còn một nửa), như trước | ✓ |
| G2 | Bấm sớm khi đã nghe Tell 1 | Tiếng tick ngắn, khóa riêng phản ứng đó 0.12 s, bấm lại đúng lúc vẫn được chấm | ✓ |
| G3 | Saber đơn lẻ như ở Sprint 1 | Tell và phán định như cũ (chỉ khác: 2 nhát, Stagger 1.0 s) | ✓ |

Mục G là **hồi quy**: kiểm lại những gì đã đúng ở Sprint 1 (DEV-05) không bị DEV-07 làm hỏng. Chỉ bật Saber (mặc định lúc vào).
- G1: không có đòn nào tới, bấm Parry dồn liên tục (≥ 3 lần/giây) rồi Parry nhát Saber → Perfect khó ra hơn hẳn so với bấm 1 lần (log có `[mashed: Perfect window halved]`).
- G2: nghe Tell 1 xong bấm Parry ngay (rất sớm) → tiếng tick ngắn nhỏ; bấm lại đúng lúc Tell 2 vẫn được chấm Perfect/Partial bình thường.
- G3: chỉ Saber, chơi vài lượt như ở Sprint 1: Tell 1 → Tell 2 → phán định như cũ; khác duy nhất là combo 2 nhát và Stagger 1.0 s.

(cũ: "Không rõ ý nghĩa của việc test mục này và cách test như nào nên tôi chưa test")

Q: Nên xem xét thêm cơ chế chống spam giống như nút Roll vào nút Strike và Parry (nhấn liên tục nút Strike khi Strike chưa hồi là không tính).

### I. Sửa sau playtest 09/12 (S1–S7)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| I1 | S1: bấm F2, xem readout; bấm F2 lần nữa | Dòng `F2 ARMED`, log `[Debug] F2: ...`; lần 2 tắt | ✓ |
| I2 | S1: F2 rồi Parry Perfect một nhát Saber | Log `PARTIAL` dù bấm đúng nhịp; dòng `F2 ARMED` mất; lần sau lại Perfect bình thường | ✓ |
| I3 | S1: F2 rồi bấm Parry sai phía | Vẫn `HIT (WrongSide)`; F2 vẫn ARMED | ✓ |
| I4 | S1: chém combo 1-2-3 rồi chém trong Stagger (Counter) | Khối vàng nháy ở pha Active mỗi nhát; Counter là khối **xanh lơ** | ✓ |
| I5 | S2: Dodge, rồi Dodge liên tục trong 0.35 s sau khi roll xong, có Spear tới | Các lần bấm thêm không roll, không âm, không được chấm; Spear `HIT (Unanswered)` | ✓ |
| I6 | S3b: sau khi nghe Tell 1 của Saber, đi ra sau lưng nó (bên trái, x < −1.8) trước khi nhát chém tới, không bấm gì | Log `MISS ... out of reach (miss)`; không mất máu, không tiếng trúng đòn | ✓ |
| I7 | S3b: đứng cách Saber hơn 2.7 u (x > +0.9), Parry đúng nhịp | `MISS`, **không** Stagger, không Hở, không clang | ✓ |
| I8 | *(làm lại, T7)* Đứng yên chỗ sinh ra, Parry Perfect, thử cả bấm hơi sớm | Perfect + Stagger. Tiếng clang phát **ngay lúc bấm** (không còn trễ tới T như sau S3b); Stagger thấy đủ 1.0 s (cũ: ✓, lúc đó clang phát ở T) | ✓ |
| I9 | *(làm lại, T2)* Dart Thrower: nghe **Tell 1** (chùm chìa khóa) rồi roll 4 u sang bên ngay (trước Tell 2), không bấm gì thêm | `MISS ... out of reach (miss)`, không trúng, không Hở. Điểm nhắm giờ chốt lúc Tell 1; roll sau Tell 2 thì không kịp (Tell 2 chỉ cách T 0.11 s) (cũ: "✗ và Darts bị phóng ra luôn luôn trúng người chơi kể cả khi tôi đang đứng ở mép phải màn hình" — xem J7) | ✓ |
| I10 | S3b: Dart Thrower, đứng yên Strike Perfect | Như E2/E3: bay ngược, 15 sát thương lúc tới | ✓ |
| I11 | S4: đứng ở x = 0 (cách Dart Thrower 8 u), nghe Tell 1/Tell 2 | Nhỏ hơn nhưng vẫn rõ, sáng; so với Saber cùng khoảng cách thì Saber đục hơn (Saber giữ mức lọc cũ 2 kHz) | ✓ |
| I12 | S6: bật Saber + Spearman | Hai địch xen kẽ, không bao giờ chồng tell; tắt một con thì con còn lại đánh đều 4–4.5 s một lượt như cũ | ✓ |
| I13 | S6: Perfect một địch giữa lượt của nó | Địch kia được lượt sớm hơn (≥ 0.8 s sau lúc Stagger), không chờ hết combo cũ | ✓ |
| I14 | S7: để địch chém trúng | Nghe `sfx_hit_taken_ph` (giữa, hơi lệch về phía địch) | ✓, tuy nhiên không nghe rõ cái nào là âm thanh chém trúng và cái nào là âm thanh bị chém trúng. Phần này sẽ do các task AUD xử lý. |
| I15 | S7: Strike vào Hở / Stagger / Counter | `sfx_strike_connect_ph` từ phía địch, sau tiếng vung | ✓ |
| I16 | S7: Strike vào địch lúc nó không bị gì | `sfx_strike_guarded_ph` từ phía địch | ✓ |

### J. Sửa sau playtest lần 2 (T1–T3, T7)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| J1 | T1: bấm Strike, Shift ngay trong Startup (khối mờ đầu) | Không khối vàng, roll ngay; Saber không mất máu, không tiếng connect/guarded | ✓ |
| J2 | T1: bấm Strike, Shift lúc **khối vàng** đang hiện (Active, 3–4 frame) | Khối vàng chạy hết (nhát chém vẫn trúng nếu trong tầm) rồi mới roll; không có khối mờ Recovery | ✓ |
| J3 | T1: đang roll, bấm Strike liên tục | Không khối nào hiện trong lúc roll; console `[PlayerStrike] Strike pressed during a dodge: ignored.`; roll xong bấm lại thì chém bình thường (Combo 1) | ✓ |
| J4 | T1: Shift lúc Dodge đang hồi (ngay sau một roll) giữa một nhát chém | Nhát chém **không** bị hủy (Dodge không ra được thì không làm gì, như S2) | ✓ |
| J5 | T2: Dart Thrower (−8), đứng yên chỗ sinh ra, không bấm | Bị trúng (`HIT (Unanswered)`) như cũ | ✓ |
| J6 | T2: nghe Tell 1 của Darts rồi roll 4 u ra xa ngay | `MISS`, không mất máu (giống I9) | ✓ |
| J7 | T2: đi sang phải tới x = +4 (cách Dart Thrower 12 u, chắc chắn ngoài 10 u), đứng yên vài lượt | Dart Thrower **không ném**: không Tell, console `player farther than 10 u, skips its turn` (một lần); địch khác vẫn đánh bình thường. Quay lại x = 0 thì nó ném lại | ✓ (cũ, đo ở x > +2.5) |
| J8 | *(làm lại, U1)* Bật cả 3, đứng ở x = 0, mở mắt, xem dòng `Turns:` trên readout, đếm lượt 2–3 phút | Dòng `Turns: [A A \| B \| C C] → k/5` khớp với thứ tự đòn thật; **mỗi khối** có hai địch đánh 2 lượt liền; không bao giờ 3 lượt liền (khối sau không mở bằng địch vừa đánh xong); địch nào cũng có lượt trong mỗi khối (cũ, T3: "✗. Đánh xoay vòng, không xảy ra trường hợp 1 địch đánh 2 lượt liên tiếp") | ✓ |
| J9 | *(làm lại, U1)* Chỉ bật 2 địch (vd. Saber + Spearman) | Khối 3 lượt, vd. `Turns: [Saber Saber \| Spear] → 1/3`: một địch 2 lượt liền, địch kia 1 lượt; không bao giờ 3 lượt liền. Hai lượt liền của **cùng** một địch: Tell 1 đúng 0.8 s sau nhát cuối (không lệch); đổi địch thì 0.8–1.2 s. Với 2 địch, khối sau luôn mở bằng địch khác địch cuối khối trước, nên thực tế hai địch thay nhau theo cụm 1–2 lượt (cũ, T3: "✗, tương tự J8, không xảy ra") | ✓ |
| J10 | T7: Parry Perfect Saber, bấm hơi sớm (vẫn trong cửa sổ) | Tiếng **keng phát đúng lúc bấm**, readout/log hiện ngay lúc bấm, Saber trắng ngay | ✓ |
| J11 | *(làm lại, U2)* Spearman (+2.5), đứng chỗ sinh ra, quay lưng/giữ A rồi Dodge (roll ra xa): (a) bấm **sớm**, đầu cửa sổ Perfect (~0.15–0.2 s trước Tell 2 đâm); (b) bấm **sát T** | Readout/log có dòng `Dodge vs Spearman: predicted X u at T (reach 3.0) → …`. (a) X > 3.0 → `MISS` ngay lúc bấm, không Stagger, không `sfx_dodge_spear`. (b) chưa kịp ra khỏi tầm (X ≤ 3.0) → vẫn `PERFECT` + Stagger: đúng luật, không phải lỗi (cũ, T7: "Vẫn hiện Perfect mà ... Bạn tính sửa gì hay sao?") | ✓ |
| J12 | T7: như J11 nhưng quay mặt về Spearman (roll về phía nó) | Roll xuyên ra sau lưng; Perfect + Stagger + `sfx_dodge_spear` **ngay lúc bấm** | ✓ |
| J13 | T7: Darts: nghe Tell 1, roll 4 u ra xa, rồi quay về phía tên ném Strike đúng nhịp Tell 2 | `MISS`, không tiếng cut, không bay ngược, HP tên ném không đổi | ✓ |
| J14 | T7: đứng sau lưng Saber (x < −1.8) sau Tell 1, không bấm | Vẫn `MISS` lúc T như I6 (không bấm thì xét tầm tại T) | ✓ |

### K. Sửa sau playtest lần 3 (U1–U4)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| K1 | U1: chỉ Saber (lúc vào) | Dòng `Turns: own rhythm`; Saber đánh theo nhịp riêng như cũ (combo 2 nhát, nghỉ 4 s sau nhát cuối) | ✓ |
| K2 | U1: đang bật cả 3, bấm **3** tắt Dart Thrower giữa khối | Từ lượt kế tiếp có khối mới 3 lượt chỉ có Saber và Spearman (`→ 1/3`); bật lại (3) thì ~2 s sau có khối mới 5 lượt | ✓ |
| K3 | U1: bật cả 3, đi sang x = +4 (ngoài 10 u của Dart Thrower) | Dart Thrower bỏ lượt, khối mới 3 lượt không có Darts; quay về x = 0 thì có khối 5 lượt lại | ✓ |
| K4 | *(làm lại, V2)* Bật Saber + Spearman, mở Console. Khi có dòng `[Turns] Saber Bandit attacks … → k/3` mà **ô kế tiếp** trong khối cũng là Saber (vd. `[Saber Bandit Saber Bandit \| Spearman] → 1/3`, hoặc `[Spearman \| Saber Bandit Saber Bandit] → 2/3`), Parry Perfect nhát 1 của lượt đó | Dòng Stagger ghi `Next turn: Saber Bandit`; Saber Stagger 1.0 s; lượt kế **là Saber**, Tell 1 đến **0.8 s sau khi hết Stagger** (≈ 1.8 s sau lúc bấm), dòng `[Turns] Saber Bandit attacks … → k+1/3`. Nếu Perfect rơi vào lượt **thứ hai** của Saber (`→ 2/3` với `[Saber Saber \| Spear]`, hoặc `→ 3/3` với `[Spear \| Saber Saber]`) thì lượt kế là Spearman: đúng luật, vì khối mới không mở bằng địch vừa đánh. Ghi lại `→ k/3` lúc Perfect (cũ: "✗, tôi parry perfect xong thì luôn tự động lượt ra đòn tiếp theo là của Spearman cứ không phải của Saber mặc dù đang đến lượt Saber ra 2 đòn liên tiếp") | ✓ |
| K5 | U1: Strike Perfect Darts khi Dart Thrower có lượt đôi | Ám khí bay về và làm nó Stagger như E3; lượt thứ hai của nó chỉ bắt đầu sau khi ám khí tới và hết Stagger (không có Tell bị cắt giữa chừng) | ✓, K4 lỗi ở Saber nhưng ở đây K5 lại hoạt động ổn ở Dart Thrower |
| K6 | U2: Dodge Spear vài lần ở các khoảng cách / hướng khác nhau | Mỗi lần có dòng `Dodge vs Spearman: predicted …`; roll bị kéo xuyên thì `roll pulled through, always in reach → PERFECT`; roll kết thúc sau lưng nó thì `predicted behind it, …` | ✓ |
| K7 | U3: chỉ Dart Thrower (bấm 1 tắt Saber, bấm 3), đứng x = 0, **spam** Strike quanh Tell 2 | Perfect khó ra hơn hẳn; log có `[mashed: Perfect window halved]` | ✓ |
| K8 | U3: như K7 nhưng bấm Strike **một lần** đúng nhịp (lần trước cách > 0.3 s) | Perfect như cũ, không có `[mashed …]` | ✓ |
| K9 | *(làm lại, V3)* Không có Darts, chém combo 1-2-3 nhanh tay, **không** giữ A/D; rồi thử chém xong bấm A/D ngay | Không giữ A/D: combo như A2/A4. Bấm A/D lúc khối mờ cuối (Recovery): đi ngay, không còn khựng (cũ: "Hơi bị delay 1 chút rồi, việc này khiến cho phần di chuyển bị khựng") | ✓ |
| K10 | U4: chỉ Saber, đứng x = +1.5 (ngoài tầm 2.7 u), bấm **F2**, Parry đúng nhịp | `MISS`; dòng `F2 ARMED` **vẫn còn**. Quay về chỗ sinh ra, Parry đúng nhịp → `PARTIAL`, `F2 ARMED` mất | ✓ |

### L. Sửa sau playtest lần 4 (V1–V3)

| # | Làm gì | Mong đợi | ✓/✗ |
| --- | --- | --- | --- |
| L1 | V1: chỉ Dart Thrower, Perfect Darts 2 lần để hạ nó; ở lần 2 bấm Strike liên tục trong lúc ám khí bay về | Lúc ám khí tới: log `reflected darts hit for 15` → `[Damage] Dart Thrower: 10 dmg (not a Strike), killed` → `Dart Thrower died` → `[Combat] Dart Thrower is down`. **Không** có dòng `[Strike] Dart Thrower: guarded (0)` nào sau khi nó chết, không tiếng guarded | ✓ |
| L2 | V1: lần Perfect đầu (25 → 10) | Log `[Damage] Dart Thrower: 15 dmg (not a Strike)`, không còn `[Strike] … guarded (0)` cho sát thương ám khí | ✓ |
| L3 | V1: Saber, Perfect rồi Counter + Strike tới chết, bấm Strike thêm vài lần ngay sau nhát kết liễu | Chỉ một dòng `… killed`, rồi `is down`; các nhát sau chém gió (không dòng `[Strike]`, không connect/guarded) | ✓ |
| L4 | V2: bật cả 3, Strike Perfect Darts khi Dart Thrower có lượt đôi (như K5) | Như K5; Tell 1 lượt thứ hai của nó đến 0.8 s sau khi hết Stagger; dòng Stagger ghi `Next turn: Dart Thrower` | ✓ |
| L5 | V3: chém 1 nhát, đang khối mờ cuối (Recovery) thì bấm A hoặc D | Khối mờ tắt ngay, đi ngay; console `Recovery cancelled by walking (A/D)`; bấm Strike tiếp là **Combo 1** (combo về nhát 1) | ✓ |
| L6 | V3: **giữ** D từ trước rồi bấm Strike liên tục (combo nhanh tay) | Mỗi nhát: đứng yên trong khối mờ đầu + khối vàng, rồi đi ngay khi tới Recovery; vì Recovery bị hủy nên combo **luôn là Combo 1** và lần bấm đệm bị bỏ. Muốn ra Combo 2–3 phải **nhả** A/D. Ghi cảm giác: có khó chịu không? | ✓ |
| L7 | V3: bấm A/D trong khối mờ đầu (Startup) hoặc khối vàng (Active) | Không đi, không quay mặt cho tới hết Active (giữ A5) | ✓ |
| L8 | V3: Counter (Perfect rồi Strike vào Stagger), bấm A/D lúc khối xanh lơ đã tắt | Recovery của Counter bị hủy, đi ngay; i-frames hết | ✓ |
| L9 | V3: nhảy lên, Strike trên không, bấm A/D | Như cũ (trên không vốn không khóa chân) | ✓ |
