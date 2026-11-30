# Checklist cảm giác di chuyển (TEST-01)

Dùng cho **TEST-03** (S1, sau DEV-02 và DEV-03) và mỗi lần đổi thông số trong
`PlayerMovementConfig`. Con số mục tiêu lấy từ GDD 2.1, 2.2 và 2.8; đó là điểm
khởi đầu, được phép chỉnh khi thấy không ổn.

**Đạt khi** không mục nào bị chấm **Khó chịu** (kế hoạch mục 6, "Cảm giác di chuyển").

## Chuẩn bị

- Bản build Windows hoặc Play Mode, 60 FPS, phòng thử có vực 4 u và bậc cao 5 u (DEV-03).
- Chỉ thử bằng **bàn phím** (dự án không hỗ trợ gamepad).
- Chơi trước với màn hình sáng (chưa có Echo), sau đó chơi lại trong tối khi đã có Echo (S3).
- Ở 60 FPS, 1 frame ≈ 0.017 s. Để xem từng frame trong Unity: bấm **Pause**, rồi **Step** (nút cạnh Pause).

## Cách chấm

- **Ổn**: đúng ý, không nghĩ tới nó khi chơi.
- **Hơi lạ**: chơi được nhưng thấy gợn; ghi lý do.
- **Khó chịu**: làm hỏng việc chơi; phải chỉnh trước khi qua mục kế.

## Checklist

Ngày: 26/11/2026 (thử lại sau khi bỏ bám mép: 30/11/2026) Build/commit: Play Mode, `5539cf1` + nhánh `test/03-movement-tuning` Thiết bị: Bàn phím

| # | Mục | Mục tiêu (GDD) | Cách thử | Kết quả | Ghi chú |
|---|---|---|---|---|---|
| 1 | Tốc độ chạy tối đa | 9 u/s (2.1) | Chạy hết 18 ô liền: mất khoảng 2 s | Ổn | |
| 2 | Tăng tốc mặt đất | 120 u/s², tối đa sau 0.075 s ≈ 4–5 frame (2.1) | Đứng yên rồi bấm chạy: nhân vật đi ngay, không trượt chậm | Ổn | |
| 3 | Giảm tốc mặt đất | 180 u/s², dừng sau 0.05 s ≈ 3 frame (2.1) | Đang chạy thì thả phím: dừng gần như ngay, không trôi | Ổn | |
| 4 | Đổi hướng trên mặt đất | Theo mục 2–3 | Đang chạy thì bấm ngược chiều: quay đầu dứt khoát | Ổn | |
| 5 | Điều khiển trên không | Gia tốc 80, giảm tốc 40 u/s² (2.1) | Thả phím giữa không trung: vẫn trôi theo quán tính; đổi hướng được nhưng chậm hơn mặt đất | Ổn | |
| 6 | Nhảy | Cao 3.5 u, đỉnh sau 0.38 s (2.1) | Nhảy lên bậc 3 ô được, bậc 4 ô thì không | Ổn | |
| 7 | Nhảy theo độ dài nhấn | vy × 0.45 khi thả sớm (2.1) | Nhấn nhanh: nhảy thấp; giữ: nhảy cao. Hai mức phải khác rõ | Ổn | |
| 8 | Nhảy đôi | Cao thêm 2.5 u, 1 lần mỗi lần rời đất (2.1) | Lên được bậc 5 u; không có lần nhảy thứ ba | Ổn | |
| 9 | Rơi | Trọng lực × 1.8, tối đa 20 u/s; khựng nhẹ ở đỉnh (× 0.5 khi \|vy\| < 2 u/s) (2.1) | Rơi nhanh hơn lúc lên; ở đỉnh nhảy có một nhịp lơ lửng ngắn | Ổn | |
| 10 | Coyote time | 0.10 s; 0.13 s gần vực và gai (2.8) | Chạy khỏi mép rồi mới bấm nhảy: vẫn nhảy được | Ổn | |
| 11 | Jump buffer | 0.12 s (2.8) | Bấm nhảy ngay trước khi chạm đất: nhân vật nhảy ngay lúc chạm | Ổn | |
| 12 | Corner correction / ledge pop | ≤ 0.25 u / ≤ 0.2 u (2.8) | Nhảy cụng góc trần, hoặc nhảy sát mép bục: được đẩy qua, không bị kẹt | Ổn | |
| 13 | ~~Bám mép~~ | Đã bỏ khỏi game (TEST-03, 26/11/2026) | — | Đã bỏ | Lần chấm 26/11 bị Khó chịu nên đã bỏ tính năng; từ lần sau bỏ qua mục này |
| 14 | Rơi xuyên nền một chiều | Giữ Xuống 0.3 s (2.1, 2.9) | Đứng trên nền một chiều, giữ S: rơi sau 0.3 s; chạm S nhanh thì không rơi | Ổn | |
| 15 | Rơi cao | Không mất máu; rơi > 8 u thì khựng 0.25 s, trừ khi Dodge lúc chạm đất (2.1) | Rơi từ trên 8 ô: có khựng; rơi lại và Dodge đúng lúc chạm: không khựng | Ổn | |
| 16 | Roll | 4 u trong 0.3 s, xuyên kẻ địch, i-frame 0.2 s đầu, hồi 0.35 s (2.2) | Roll qua 4 ô; roll xuyên qua một địch đứng yên; bấm liên tục: có nhịp nghỉ | Ổn | |
| 17 | Air-dash | Ngang 3.5 u trong 0.15 s, 1 lần mỗi lần rời đất, i-frame 0.12 s (2.2) | Nhảy rồi Dodge: lướt ngang khoảng 3–4 ô, không lướt lần hai | Ổn | |

## Điều chỉnh thông số (TEST-03 cần ít nhất 3 dòng)

| Thông số | Trước | Sau | Vì sao (mục số mấy, cảm giác gì) |
|---|---|---|---|
| Bám mép: `ledgeGrabReach`, `ledgeClimbTime`, `ledgeClimbRiseFraction` | 0.3 u, 0.2 s, 0.5 | Bỏ hẳn tính năng | Mục 13 bị chấm Khó chịu nên bỏ bám mép (quyết định 26/11); vực 5 u vẫn ra được bằng nhảy + nhảy đôi (6 u) |
| | | | |
| | | | |

Đổi con số nào trong GDD 2 thì ghi một dòng change log trong GDD (kế hoạch mục 2).
