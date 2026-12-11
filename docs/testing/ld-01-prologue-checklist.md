# Checklist chơi thử LD-01 (Prologue) + ART-06 (tileset sân môn phái)

Checklist chơi thử cho scene Prologue: 8 nhịp, Elder, hồi sinh, cảnh sảnh, phím nhảy nhịp, và tileset sân môn phái của ART-06. Cột **Test**: ✓ = có EditMode test phủ phần logic (vẫn nên nhìn khi chơi). Cột **✓/✗** là kết quả lượt chơi thử cuối (11/12/2026).

**"Nhịp"** là một đoạn kịch bản Prologue: **1** sân sau (từ lúc tỉnh dậy tới trước trận đầu), **2–4** trận Saber rồi Spearman (cùng trận A), **5** trận Dart Thrower (trận C, trên mái), **6** trận hai phía (trận D, hai bandit), **7** sảnh cháy (cảnh xà rơi), **8** cổng (Sect Leader, tới hết).

Chuẩn bị: mở `Assets/_Project/Scenes/Prologue.unity`, Play. Đeo tai nghe. Góc trái trên, dưới thanh máu, có dòng chữ nhỏ ghi đang ở nhịp mấy, đang chờ điều gì và tường đang khóa hay mở. Giữ **Shift** rồi bấm số **1…8** để nhảy tới đầu nhịp đó (chỉ có trong Editor và bản Development).

## Kết quả các lượt chơi thử

- **Lượt 1 (11/12/2026)**, bản đầu: 26 dòng của LD-01 và 4 dòng tile của ART-06. Tất cả ✓, trừ 3 dòng (hồi sinh, phím nhảy nhịp, không còn đồ phòng thử) bị ghi "không rõ mô tả" vì checklist viết khó hiểu. Sau khi chơi, người dùng yêu cầu 4 thay đổi thiết kế: Saber và Spearman chạy vào cùng một trận, Elder nhắc khi đẩy vào tường trận, Dart Thrower đứng sát mép mái, làm lại cảnh xà ở sảnh.
- **Lượt 2 (11/12/2026)**, sau 4 thay đổi đó: tất cả ✓, trừ phím nhảy nhịp ✗. Nguyên nhân: trong Editor, Ctrl + 1…9 là phím tắt mở cửa sổ của Unity (Ctrl + 7 mở Profiler), Editor chặn trước khi game đọc được. Đã đổi sang **Shift + 1…8** và dời dòng chữ debug xuống dưới HUD. Đã kiểm tra trên bản Development chạy thật: Shift + 2 và Shift + 7 nhảy đúng nhịp, dòng chữ hiện đúng chỗ (`production/qa/evidence/ld-01-debug-readout.png`, `ld-01-debug-jump-hall.png`). Dòng 21 dưới đây chờ người dùng thử lại trong Editor. Dòng "Ctrl + 7 giữa cảnh sảnh" của lượt 2 đã bỏ theo ý người dùng; logic chạy lại cảnh vẫn có test.

## A. Nhịp 1 → 8

| # | Kiểm tra | Test | ✓/✗ |
|---|---|---|---|
| 1 | Nhịp 1: chuông, Elder nói P1-01, P1-02 (khóa điều khiển, bấm E), Elder đứng sau lưng ~2 u. Nhảy đơn lên xe và mái A; mái A → mái B cần nhảy đôi; xuống 3 bậc không bị tiếp đất nặng. Elder chờ ở mép đoạn nền, đi xa thì hiện ra sau lưng. | ✓ | ✓ |
| 2 | Vào trận A (qua x 60): tường bật, camera trượt mượt về giữa trận rồi đứng yên, Elder đứng gần tường trái. Lúc này chưa có Saber trong khung. | ✓ | ✓ |
| 3 | Saber hiện ở mép phải trận và chạy vào (trượt ngang đều, ~6 u/s), dừng cách bạn ~1.5 u. Trong lúc nó chạy: không có tiếng tell, không có combo, chém trúng nó cũng không ăn. | ✓ | ✓ |
| 4 | Saber dừng rồi mới: Tell 1 kêu một lần không đánh → TEACH P2-01, P2-02 → 0.5 s sau vào đánh. Bị trúng lần đầu → P2-04, bấm sớm lần đầu → P2-05 (mỗi câu một lần). | ✓ | ✓ |
| 5 | Chạy tới sát tường phải (x > 75) ngay khi vừa vào trận: Disciple tự đi về giữa trận, điều khiển khóa trong lúc đi, tới nơi quay mặt sang phải, rồi Saber mới chạy vào. | ✓ | ✓ |
| 6 | Stagger đầu → P3-01; Stagger hết mà không Counter → P3-02 (một lần); Saber chết → P3-03. Tường trận A vẫn bật, camera vẫn giữ. Sau P3-03 Spearman chạy vào từ bên phải, dừng cách ~2.5 u, Tell 1 một lần, TEACH P4-01, P4-02. | ✓ | ✓ |
| 7 | Giết Saber khi đang đứng sát tường phải: Disciple tự đi về giữa trận rồi Spearman chạy vào từ bên phải. | ✓ | ✓ |
| 8 | Perfect Dodge Spearman: bị kéo ra sau lưng nó mà không đụng tường phải (sau lưng nó luôn còn ≥ 5 u); P4-04 một lần. Spearman chết thì tường trận A mở. | ✓ | ✓ |
| 9 | Trong trận khi còn địch: đứng sát tường và bấm giữ hướng vào tường (cả khi nhảy vào tường) → Elder nói P0-02 "You have to defeat it first."; giữ tiếp thì không nói lại trước ~6 s; lúc đang có hộp thoại thì không nói. | ✓ | ✓ |
| 10 | P0-02 cũng có ở trận C và trận D (cả hai tường của D). Không có ở sảnh, không có sau khi trận đã mở, không có trong lúc chờ Spearman sau P3-03. | ✓ | ✓ |
| 11 | Trận C (qua x 88): Dart Thrower đứng sát mép trái mái. Đánh bật ám khí khi đứng dưới sân cách 6–10 u: đường bay về không xuyên qua mái, kết thúc ở mép thân phía bạn. TEACH P5, P5-04 một lần, chết thì mở. Lên mái đứng sát nó: Strike ngoài cửa sổ bị đỡ, vẫn phải đánh bật ám khí hoặc chờ Hở. | ✓ | ✓ |
| 12 | Trận D (qua x 118): tới x 124 hai bandit hiện, CALL vũ khí tắt, Elder chạy tới ~129 chặn, P6-01. P6-02 / P6-04 ở mỗi Tell 1 của bandit trái / phải. Bandit trái chết → P6-03, Elder bị đẩy lùi và nhấp nháy, bandit phải vào đánh. Cả hai chết: mở tường, CALL bật lại. | ✓ | ✓ |
| 13 | Sảnh (qua x 138): tường bật, camera giữ, điều khiển khóa, Tea về 2. Elder đi trước (chậm, ~3 u/s) tới khoảng trống giữa hai xà (x 147) rồi quay lại nhìn; Disciple tự đi tới ~144; P7-01 "The gate is just ahead…" chạy chữ. | ✓ | ✓ |
| 14 | Sau khi P7-01 hiện hết chữ (+0.4 s) và Elder đã quay lại: tiếng gỗ nứt phía trên Elder (nghe lệch về phía Elder), câu P7-01 bị cắt; ~0.3 s sau vài ô cam (bụi, tàn lửa) rơi trên đầu Elder. | ✓ | ✓ |
| 15 | Disciple tự lao tới chỗ Elder (~0.4 s); Elder bị đẩy sang phải ~2.5 u và nhấp nháy. Khối xà cam rơi từ mép trên khung xuống, trúng Disciple ~1.0 s sau tiếng nứt: máu còn 30, tiếng xà + tiếng trúng đòn, rung Hit, Disciple khuỵu ~0.8 s, khối xà nằm lại trên sàn. | ✓ | ✓ |
| 16 | Elder nói P7-05 "Child! That was meant for me." rồi P7-02 (icon Tea sau 3 s). Disciple đứng dậy thì điều khiển trở lại. Không thể chết trong cảnh này. | ✓ | ✓ |
| 17 | Chưa uống Tea thì sảnh không mở. Uống → P7-04 (đè P7-02), xong thì tường mở. | ✓ | ✓ |
| 18 | Nhịp 8 (qua x 162): hết điều khiển, sáo, Sect Leader (khối vàng), P8-01, P8-02, nhát chém đỏ, Elder ngã (nằm trên nền), P8-03, Disciple ngã, màn tối dần, P8-04, P8-05 chữ trắng giữa màn đen tự chạy, màn kết thúc "Prologue complete — Hub not built yet (DEV-12)", R chơi lại từ đầu. | ✓ | ✓ |

## B. Hồi sinh, phím debug, không còn đồ phòng thử

| # | Kiểm tra | Test | ✓/✗ |
|---|---|---|---|
| 19 | Cố tình để bị đánh chết ở trận Saber/Spearman, ở trận Dart Thrower và ở trận hai phía. Mỗi lần: sống lại ở đầu chính trận đó, đầy máu, 2 lượt Tea; địch của trận đó sống lại (Saber/Spearman chạy vào lại, tới nơi là đánh luôn, không Tell một lần, không TEACH); địch của trận trước vẫn chết; Elder nói "Up! Again."; Elder không nói lại các câu dạy dài. | ✓ | ✓ |
| 20 | Prologue không còn đồ của phòng thử: bấm F1 không làm màn hình đen, không có bảng số combat, các phím 1/2/3/0/F3/F4/F8/F9 không làm gì, không có khung đỏ quanh nhát chém. | ✓ | ✓ |
| 21 | Giữ Shift rồi bấm số 1…8: nhảy thẳng tới đầu nhịp tương ứng (1 sân sau … 8 cổng), người chơi và Elder ở điểm hồi sinh của nhịp, địch các nhịp trước đã chết. Dòng chữ nhỏ ở góc trái trên, dưới thanh máu và Tea, ghi đang ở nhịp mấy và đang chờ điều gì (ví dụ "Saber running in", "P7-01 typed out", "a drink of Tea"). Bấm Shift một mình vẫn Dodge như thường. | ✓ | chờ thử lại |

## C. Âm thanh, màu, tile (ART-06)

| # | Kiểm tra | Test | ✓/✗ |
|---|---|---|---|
| 22 | Lửa nghe nhỏ, có vị trí, không che tell. Âm placeholder (chuông, gỗ nứt, xà rơi, sáo, Elder ngã) nghe tạm được, không che tell. | | ✓ |
| 23 | Rung: mất máu thật do đòn địch → rung nhẹ; Counter trúng → rung nhỏ hơn. Không rung khi Perfect, Partial, Strike thường, Dodge, tell, hay khi đang bất tử. | ✓ | ✓ |
| 24 | Elder (khối xanh) và Sect Leader (khối vàng) dễ phân biệt với Disciple và địch. | | ✓ |
| 25 | Cả Prologue là đá lát sân: không còn ô xám, mép / góc / góc lõm (bậc xe, nhà A, nhà B, bậc xuống, mái trận C, cổng) nối liền không đứt. | ✓ | ✓ |
| 26 | Sảnh: 2 xà có cột (cột ở x 140 và 151), cột chìm vào nền (không tưởng là vật cản), đi xuyên qua được; xà đứng lên được bằng nhảy đôi. | ✓ | ✓ |
| 27 | Disciple, địch, Elder vẫn tách rõ khỏi nền đá. Biết trước: địch greybox màu Ash trùng sắc độ viền đá, nhất là Dart Thrower trên mái; sprite thật ở ART-05 sẽ giải quyết. | | ✓ |
| 28 | Ảnh `production/qa/evidence/art-06-ash-sample.png`: tro và đá sạch nối liền, mặt tro đổi xen A/B, vài đốm than. | ✓ | ✓ |

## Điểm lệch đã chấp nhận

1. Tea nạp về 2 thêm một lần lúc xà rơi (spec chỉ nói lúc vào sảnh), để không bao giờ kẹt ở sảnh vì đã uống hết Tea trước khi xà rơi.
2. Saber chết mà chưa từng bị Stagger (ví dụ đánh vào Hở) cũng sang nhịp 3 và nói P3-03, để không kẹt ở nhịp 2.
3. Rung khi trúng đòn / Counter nối trong `PlayerHealth`, nên CombatSandbox cũng rung (đúng luật GDD 2.10 / GD-07).
4. Người chơi bắt đầu ở x 2, Elder ở x 4, Elder chặn nhịp 6 ở x 129: lấy theo `PrologueLayout`, không theo chữ trên bản đồ. Saber và Spearman cũng vào từ điểm trong layout (x 76.5), ẩn tới lúc bắt đầu chạy.
5. Elder, Sect Leader, xà rơi, nhát chém và bụi dùng một sprite trắng tô màu palette (`ph_block_white.png`), vì sprite greybox xám nhân màu ra gần như đen.
6. Elder ngã được nhấc lên nửa bề rộng để nằm trên nền. Disciple ngã ở nhịp 8 là xoay thân 90°, khuỵu ở nhịp 7 là thân co còn 60 % chiều cao (hình tạm tới ART-05).
7. Ảnh bằng chứng `ld-01-*` dựng trong edit mode (bố cục, màu, chữ, HUD); nhịp, âm thanh và cảm giác do checklist này kiểm. Hai ảnh `ld-01-debug-*` chụp từ bản Development chạy thật.
8. Elder chỉ đi trên các đoạn nền builder tính từ bản đồ; ở nhịp 5 Elder đứng phía trái mái trận C, khi người chơi đi xa thì hiện ra sau lưng.
9. Cảnh sảnh: Elder bị đẩy một lần, ngay lúc Disciple tới chỗ Elder; trong 0.4 s lao, thân Disciple chồng lên Elder một chút. Khối xà nằm lại ngay dưới chân Disciple.
10. Cảnh sảnh không bao giờ kẹt: nếu không nhận được báo P7-01 hiện xong chữ, mốc chữ lấy lúc câu kết thúc; nếu Elder không tới được x 147, mốc lấy lúc Elder đứng yên.
11. Hình ám khí bay về tới mép thân Dart Thrower (không về tâm); đổi cả trong CombatSandbox, chỉ là hình, không đổi luật hay nhịp.
12. Shift + số chỉ nhảy nhịp khi số được bấm trong lúc giữ Shift; Shift trái vẫn là Dodge, nên bấm phím nhảy nhịp cũng có một cú Dodge (chỉ là phím debug).
