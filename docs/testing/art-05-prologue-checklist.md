# Checklist chơi thử ART-05 (sprite và Animator Prologue)

Checklist chơi thử cho phần hình của ART-05 trong scene Prologue: Disciple, Elder, ba loại quái, xà cháy, tàn lửa, lửa, phi tiêu, xác quái. Đánh dấu [x] là đạt ở lượt chơi thử cuối (12/12/2026).

**"Nhịp"** là một đoạn kịch bản Prologue: **1** sân sau, **2–4** trận Saber rồi Spearman, **5** trận Dart Thrower, **6** trận hai bandit, **7** sảnh cháy (cảnh xà rơi), **8** cổng. Giữ **Shift** rồi bấm số **1…8** để nhảy tới đầu nhịp đó (chỉ có trong Editor và bản Development).

## Kết quả các lượt chơi thử

- **Lượt 1 (12/12/2026)**, bản đầu: ba chỗ hình bị giật hoặc trượt. Saber và Spearman trượt khi chạy vào. Disciple trượt ở tư thế nhảy khi bị dắt ở nhịp 7. Elder nhấp nháy khi đứng sau Disciple ở cuối sảnh. Đã sửa (xem `production/plans/art-05-pr.md`, mục *Sửa sau playtest lần 1*) và thêm ba dòng kiểm tra tương ứng.
- **Lượt 2 (12/12/2026)**, sau các bản sửa: tất cả dòng đạt. Hệ quả đã chấp nhận: khi Elder tới chỗ dẫn đường ở nhịp 7 và quay lại, Elder còn hiện Walk thêm khoảng 0.12 s trước khi sang Talk.

## Checklist

Mở `Assets/_Project/Scenes/Prologue.unity`, bấm Play và đeo tai nghe. Kết quả lượt chơi thử cuối (12/12/2026, sau các bản sửa ở mục *Sửa sau playtest lần 1*): tất cả dòng đạt.

- [x] Từ đầu tới cuối, cửa sổ Console không hiện lỗi đỏ.
- [x] Disciple đứng yên thì không có frame nào bị khựng lâu hơn các frame khác.
- [x] Elder đi theo Disciple: bước chân đều, mặt quay theo hướng đi, chân chạm mặt đất.
- [x] Khi Elder nói, Elder cử động nhẹ (tay/người) lặp lại. Hết câu thì Elder đứng yên lại.
- [x] Khi Elder bị đẩy, Elder lùi lại một chút và quay mặt ngược hướng bị đẩy, không nhấp nháy.
- [x] Khi xà rơi và Elder ngã, Elder nằm hẳn xuống sàn, đầu bên trái. Không có khối xoay ngang và Elder không lơ lửng.
- [x] Xà cháy nằm sát sàn, nét pixel sắc, không bị kéo giãn. Tàn lửa rơi một lần rồi tắt. Lửa cháy cạnh lối đi nhưng không che nhân vật.
- [x] Quái đứng thì thở nhẹ, đi thì bước chân, và luôn quay mặt về phía Disciple.
- [x] Saber và Spearman chạy vào trận: bước chân đều suốt đường chạy, không trượt, không chớp qua lại giữa đứng và đi.
- [x] Disciple bị dắt vào sảnh và lúc lao tới đẩy Elder: Disciple chạy bằng chân, không trượt đi và không ở tư thế đang nhảy.
- [x] Cuối sảnh, Elder đứng sau lưng Disciple: Elder đứng yên, không giật, không quay qua quay lại.
- [x] Khi nghe tiếng báo hiệu đầu tiên của đòn, quái bắt đầu thế chuẩn bị đúng lúc đó: không sớm, không muộn.
- [x] Nhát chém hoặc đâm ra đúng khoảnh khắc đòn trúng, cùng lúc với nhịp Perfect.
- [x] Dart Thrower vung tay ném ngay ở tiếng báo hiệu thứ hai. Thấy phi tiêu bay thẳng tới Disciple và biến mất ngay lúc chạm, dù bạn đỡ, né hay bị trúng.
- [x] Đánh Perfect vào phi tiêu: phi tiêu bật ngược về phía Dart, không lúc nào thấy hai chùm phi tiêu cùng lúc.
- [x] Đánh trúng quái thì thấy quái giật một cái. Khi quái bị choáng, nó đứng choáng tới hết khoảng choáng.
- [x] Quái chết: ngã xuống, nằm yên một lúc, mờ dần trong khoảng 2 giây rồi biến mất.
- [x] Chết rồi chơi lại (hoặc quái hồi sinh): xác cũ biến mất ngay, không còn xác mờ nằm lại.
