# ART-05: Sprite và Animator cho nhân vật, quái và đạo cụ Prologue

## Tóm tắt

Thay toàn bộ khối màu tạm trong Prologue bằng sprite thật: Disciple, Elder, ba loại quái (Saber, Spear, Dart), xà cháy, tàn lửa, lửa, phi tiêu. Elder, Master và ba loại quái có Animator dựng giống cách của Disciple. Animation chạy theo timing combat có sẵn và không làm đổi timing: clip ngắn hơn trạng thái thì giữ frame cuối, clip dài hơn thì chạy nhanh lên cho vừa. Logic combat, sát thương, âm thanh và luật phán đoán giữ nguyên.

## Thay đổi

**Sprite và import**
- Thêm sprite Elder, Master, Saber, Spear, Dart (32 PPU, Point, không nén, pivot Bottom) và sprite Disciple mới.
- Thêm luật import cho `prop_` và `vfx_` trong `PixelArtImportPostprocessor`.
- Prologue: xà cháy `prop_beam_burnt` hiện đúng cỡ gốc (2.97 × 0.375 u, scale 1, pixel sắc), đáy chạm sàn. Tàn lửa rơi một lượt khi xà gãy, lửa cháy lặp ở các ô cạnh lối đi, phi tiêu bật ngược dùng `vfx_dart_flight`.
- Art bible §5 và §8: Master áo trắng xám, Disciple và Elder không vẽ mắt, quy trình Gemini mới.

**Animator**
- `NpcAnimatorBuilder` (menu *Sightless → Build NPC Animators*) dựng clip và controller cho Elder, Master, Saber, Spear, Dart.
  - Mỗi dải PNG thành một clip, mỗi frame một key.
  - Controller có tham số int `State`, chuyển trạng thái tức thì từ Any State, không exit time.
  - Sprite vẽ quay sang phải; đổi hướng bằng `flipX`.
- Elder:
  - Đứng, nói (khi Elder đang có câu thoại) và đi lặp lại.
  - Bị đẩy và ngã chạy một lượt rồi giữ frame cuối. Ngã nằm đầu bên trái, không lật.
  - Bỏ hiệu ứng nhấp nháy và xoay khối 90°.
  - Clip chưởng (palm) đã tạo nhưng chưa nối, vì code chưa có đòn chưởng.
- Master chưa có nhân vật trong cảnh nên mới có controller, clip đứng và clip nói.
- Ba loại quái có 8 trạng thái: đứng, đi, Tell, đánh, hồi, bị đánh, choáng, chết.
  - Trạng thái được tính từ đồng hồ combat mỗi frame.
  - Tell bắt đầu đúng Tell 1. Frame đánh đầu tiên ở T (riêng Dart nhả ở Tell 2).
- Quái chết thì để lại một xác riêng. Xác chạy clip chết, mờ dần về trong suốt trong 2 s rồi tắt. Reset hoặc hồi sinh quái thì xác mất ngay.
- Phi tiêu Dart ném tới Disciple giờ có hình: hiện từ Tell 2, bay thẳng từ tay tới Disciple và biến mất đúng T. Khi có Perfect Strike, hình ném biến mất ngay lúc phi tiêu bật ngược hiện ra.
- Sửa clip Disciple: frame cuối từng dài gấp đôi (idle 6 frame dài bằng 7). Giờ mỗi frame dài đúng một frame.

**Thời lượng clip bị ép theo timing code**

| Trạng thái | Clip | Code | Cách khớp |
|---|---|---|---|
| Tell | 3 frame | Saber/Spear 1.5 s (Tell 1 tới T), Dart 1.388 s (tới Tell 2) | Kéo giãn đều, khoảng 0.5 s mỗi frame |
| Đòn Dart | 3 frame, 12 fps | Tell 2 sớm hơn T 0.112 s | Frame 0 ở Tell 2, frame 1 ở T (khoảng 8.9 fps) |
| Choáng | 3 frame, 0.375 s | 1.0 s | Giữ frame cuối |
| Hồi | 2 frame, 0.25 s | Khoảng hở 0.6 s | Giữ frame cuối |
| Elder bị đẩy | 2 frame, 0.25 s | 0.6 s | Giữ frame cuối |

Combo hai nhát của Saber: giữa hai nhát, Saber đứng ở frame cuối của Tell.

**Code combat (chỉ thêm, không đổi luật)**
- `RhythmEnemy`, `Spearman`, `EnemyVulnerability`: thêm event `Struck`, hàm `LiveAttackAt`, `GameTime`, `FacingDirection`, `StaggerStart`, và cờ `tintBody` để tắt việc tô màu khối tạm.

## Cách kiểm tra

**Tự động**
- EditMode: *Window → General → Test Runner → EditMode → Run All*. Kết quả mong đợi 998/998 pass.
- PlayMode (cần loa hoặc tai nghe vì đồng hồ combat chạy theo âm thanh): tab PlayMode, chạy riêng `PrologueAnimationPlayTests`. Test này gắn `[Explicit]` nên *Run All* sẽ bỏ qua. Dòng lệnh:
  ```
  Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter Sightless.Tests.PlayMode.PrologueAnimationPlayTests
  ```
  Test không ghi đè ảnh đã có. Muốn chụp lại ảnh nào thì xoá ảnh đó trong `production/qa/evidence/` trước.

**Ảnh evidence** (`production/qa/evidence/`): `art-05-fire-yard`, `art-05-hall-beam-embers`, `art-05-darts-left/right`, `art-05-play-elder-walk/pushed/fall`, `art-05-play-beam-native`, `art-05-play-<quái>-tell/attack/death/corpse-fading`, `art-05-play-dartThrower-flight`.

**Chơi thử Prologue**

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

## Ghi chú

- **Master** chưa có nhân vật nào trong cảnh dùng tới. Mới có controller và clip đứng, nói; sẽ nối khi làm Hub.
- **Chưởng của Elder:** clip đã có nhưng chưa nối, vì code chưa có trạng thái đòn chưởng.
- **Bị đánh và hồi** không có thời lượng trong code: bị đánh chạy hết clip, còn hồi kéo tới hết khoảng hở 0.6 s.
- **Cảnh `Prologue.unity`** do `PrologueBuilder` sinh ra. Sửa tay trong cảnh sẽ mất khi dựng lại.
- **Chỉ dùng cho kiểm tra:** ảnh evidence của Elder bị đẩy/ngã và quái chết được chụp bằng cách gọi thẳng lệnh trong test (đẩy, ngã, gây sát thương), không phải chơi tay. Phần chơi tay nằm trong checklist ở trên.
- **Commit đầu nhánh** (`e251a81`) có message tiếng Anh, vì nó có từ trước khi chuyển sang viết message tiếng Việt.

## Sửa sau playtest lần 1

Playtest 12/12/2026 thấy ba chỗ hình bị giật hoặc trượt. Cả ba đã sửa, và lượt chơi thử sau đó đạt hết checklist.

- **Saber và Spearman trượt khi chạy vào.** Màn chạy vào di chuyển quái theo đồng hồ game (dsp). Đồng hồ này nhảy bậc khoảng 10.7 ms, nên nhiều frame quái đứng yên. Driver tính "đang đi" theo từng frame, nên state đổi Idle/Walk liên tục và mỗi lần vào Walk lại về frame 0. Đo trong cảnh: 431 lần đổi state trong 1070 frame.
  - Thêm `LocomotionTracker`: coi là đang đi nếu đã bước ít nhất 0.01 u trong 0.15 s gần nhất, theo cùng đồng hồ game. Bỏ qua nhiễu float và bước nhảy trên 1 u.
  - Thêm `LoopClock`: vòng lặp tắt dưới 0.15 s thì giữ pha.
  - Sau khi sửa: 1 lần đổi state suốt màn chạy vào.
- **Disciple trượt ở tư thế nhảy khi bị dắt ở nhịp 7** (vào sảnh, lao tới đẩy Elder). `Teleport` mỗi frame đặt Disciple vào trạng thái "đang trên không" với vận tốc 0 trong lúc motor đóng băng.
  - Thêm `PlayerMotor.WalkFrozen`: giữ Disciple đứng trên đất và báo tốc độ đi cho animation, nên Disciple chạy clip run.
  - Vị trí, tốc độ và timing không đổi.
- **Elder nhấp nháy ở cuối sảnh.** `ElderFollowModel` coi bước trên 1e-5 u là đang đi. Từ x = 128 trở đi, một bước nhỏ nhất của số float là 1.5e-5 u. Chân Disciple đứng yên vẫn lệch một bước float giữa các frame, nên Elder đuổi theo và quay mặt mỗi frame.
  - Elder đang đứng thì bỏ qua đích lệch dưới 0.01 u, và chỉ tính là đi khi bước trên 1e-4 u.
  - Animation của Elder theo cùng nguyên tắc với quái: giữ Walk và Talk 0.15 s, giữ pha vòng lặp.
- **Hệ quả đã chấp nhận:** khi Elder tới chỗ dẫn đường ở nhịp 7 và quay lại, Elder còn hiện Walk thêm khoảng 0.12 s trước khi sang Talk, do thời gian giữ 0.15 s. Thời gian giữ 0.15 s được giữ nguyên.
- **Test hồi quy** (đều đã chạy trên code cũ và thấy fail trước khi sửa): `LocomotionTrackerTests`, `LoopClockTests`, `BoolHoldTests`, entrance theo bậc dsp trong `EnemyAnimationModelTests`, chuỗi đầu vào lật mỗi frame trong `ElderAnimationModelTests`, chân Disciple lệch một bước float trong `ElderFollowModelTests`, `PlayerAnimationSpeedTests`.
