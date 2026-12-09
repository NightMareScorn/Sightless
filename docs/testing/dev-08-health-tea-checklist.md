# Checklist chơi thử DEV-08 (CombatSandbox)

Checklist chơi thử cho DEV-08: máu, Tea, HUD, nhịp tim, chết và hồi sinh, vực / gai về SafeGround (GDD 2.6, 2.7), cùng camera GD-07 trong CombatSandbox. Cột ✓/✗ là kết quả của lần chơi thử cuối (10/12/2026); tất cả đều ✓.

Đã qua 2 vòng chơi thử. Vòng 1: 35/36 ✓, chỉ E5 ✗ (rơi vực lúc bất tử từng trừ 20 máu). Sửa: rơi vực lúc bất tử không mất máu nhưng vẫn về SafeGround. Vòng 2: E4, E5 chơi lại, đạt.

Readout góc trên trái (dưới HUD) có dòng `Player HP …/100 Tea ×…/2 <trạng thái>`; console ghi `[PlayerHealth] …` khi uống Tea, chết, hồi sinh, chạm vực / gai.
Mỗi dòng: **làm gì** → **mong đợi**. Đánh dấu ✓ / ✗ và ghi chú.

Chuẩn bị: mở `Assets/_Project/Scenes/Sandbox/CombatSandbox.unity`, Play. Đeo tai nghe. Phím: Q Tea, F5 −20 máu, F6 đầy máu + Tea, F7 Tea = 0, 1/2/3 bật/tắt địch, 0 hồi tất cả, F1 nhắm mắt, F2 ép Partial.

### A. DEV-07 với camera mới (Q9)

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| A1 | Camera đi theo người chơi trong phòng 1, không lố ra ngoài tường trái; Dart Thrower ra khỏi khung một chút cũng được | ✓ |
| A2 | Checklist DEV-07 (Saber / Spear / Darts, Parry, Dodge, Strike, Counter, Stagger, readout) vẫn chạy như trước | ✓ |
| A3 | Readout nằm dưới HUD, không che thanh máu; tiêu đề "DEV-08 …" có F5/F6/F7 và Q: Tea | ✓ |
| A4 | Pan tiếng tell vẫn đúng hướng khi camera trượt | ✓ |

### B. Trúng đòn

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| B1 | Để Saber chém trúng: −20, có tiếng trúng đòn, thanh máu ngắn lại | ✓ |
| B2 | Combo Saber trượt cả hai đòn: −40 (không i-frames giữa hai đòn) | ✓ |
| B3 | Counter đúng lúc: không mất máu, không tiếng trúng đòn; readout ghi absorbed | ✓ |
| B4 | Máu ≤ 20: thanh máu đổi sang Danger (đỏ), không nhấp nháy; có nhịp tim trầm, nhỏ, ~0.8 s, không lấn tiếng tell | ✓ |
| B5 | Lên trên 20 (Tea / F6): nhịp tim tắt, thanh về màu xanh | ✓ |

### C. Tea (Q)

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| C1 | Máu < 100, bấm Q: có tiếng uống, Tea × 2 → × 1 ngay lúc bấm; khóa điều khiển ~0.4 s (không đi, nhảy, roll, chém) | ✓ |
| C2 | Máu tăng dần mượt trong ~1 s (+60, tối đa 100) | ✓ |
| C3 | Bị trúng trong lúc đang hồi: phần còn lại mất, lượt không được trả | ✓ |
| C4 | Máu đầy / đang hồi / đang chém / đang roll / tiếp đất mạnh: tiếng "không", lượt không mất | ✓ |
| C5 | Uống lượt cuối: tiếng uống rồi tiếng bình rỗng; icon chuyển xám, "× 0" | ✓ |
| C6 | F7 rồi bấm Q: tiếng "không" | ✓ |
| C7 | Uống giữa không trung: rơi bình thường, mất điều khiển ngang trong 0.4 s | ✓ |

### D. Chết và hồi sinh

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| D1 | Chết lúc còn Tea (F5 nhiều lần hoặc để địch đánh): tiếng chết, sprite xám ~1 s, nhịp tim tắt, các đòn địch đang dở bị hủy | ✓ |
| D2 | Sau ~1 s: hồi sinh tại chỗ, đầy máu, Tea −1; địch giữ máu và trạng thái | ✓ |
| D3 | Sau hồi sinh nhấp nháy: nhanh ~1.5 s rồi chậm tới 3 s; trong 3 s đó bị đánh trúng không mất máu | ✓ |
| D4 | Không có Tell 1 mới nào trong ~2.5 s kể từ lúc chết (= hồi sinh + 1.5 s) | ✓ |
| D5 | Hết Tea (F7) rồi chết: về cửa phòng 1 (x ≈ 0), địch đang bật hoặc đã chết sống lại đầy máu ở chỗ cũ; địch tắt bằng phím vẫn tắt (Q6) | ✓ |
| D6 | Ám khí đã phản lại (Perfect với Darts) đang bay lúc chết vẫn bay tiếp và gây sát thương (Q4) | ✓ |
| D7 | Camera cắt về người chơi khi hồi sinh / về SafeGround | ✓ |

### E. Phòng 2: vực, gai, SafeGround

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| E1 | Đi sang phải qua x = 12: camera chuyển sang phòng 2 | ✓ |
| E2 | Đứng trên SafeGround x = 16, rồi rơi xuống vực (x 20–24): −20, ẩn ~0.5 s, hiện lại ở x = 16, nhấp nháy ~1 s | ✓ |
| E3 | Qua vực, đứng trên SafeGround x = 27, rồi đi vào gai (x 30–33): −20, về x = 27 | ✓ |
| E4 | Đi qua gai trong lúc bất tử: không mất máu; hết bất tử mà vẫn đứng trên gai → −20 và về SafeGround | ✓ |
| E5 | *(đổi sau playtest 1)* Rơi vực lúc bất tử: không mất máu, vẫn về SafeGround sau 0.5 s, bất tử = max(phần còn lại, 1.0 s) | ✓ |
| E6 | Vào lại phòng 2 rồi rơi vực trước khi chạm SafeGround nào: về SafeGround gần chỗ rơi nhất | ✓ |
| E7 | Coyote gần mép vực: rời mép rồi nhảy muộn (~0.13 s) vẫn nhảy được | ✓ |
| E8 | Máu ≤ 20 rồi rơi vực: chết, hồi sinh ở SafeGround (còn Tea), Tea −1 | ✓ |
| E9 | Vực / gai không chặn combo địch và không reset phòng | ✓ |

### F. HUD và phím debug

| # | Kiểm tra | ✓/✗ |
|---|---|---|
| F1 | HUD góc trên trái, cách mép ≥ 8 px, 5 đoạn, pixel vuông ở mọi kích thước cửa sổ (scale nguyên) | ✓ |
| F2 | HUD không rung khi camera rung (trúng đòn) | ✓ |
| F3 | F5: −20 (có thể chết); F6: đầy máu + Tea × 2; F7: Tea × 0 | ✓ |
| F4 | Dòng "Player HP …/100 Tea ×…/2 …" trong readout khớp với HUD và trạng thái (healing / drinking / dead / invulnerable x.x s) | ✓ |
