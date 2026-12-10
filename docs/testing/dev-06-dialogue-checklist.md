# Checklist chơi thử DEV-06 (CombatSandbox)

Checklist chơi thử cho DEV-06: hệ thống thoại (TALK / TEACH / CALL / CHOICE), tiếng blip, icon gợi ý phím (GDD 3.6, 5.2) trong CombatSandbox. Cột **Kết quả** là kết quả của lần chơi thử cuối (10/12/2026); tất cả đều ✓. Cột **Test**: ✔ = logic đó đã có EditMode test (tên fixture ghi bên cạnh); phần nghe và nhìn vẫn cần chơi thử.

Đã qua 3 vòng chơi thử. Vòng 1: 24/25 ✓, chỉ dòng 23 ✗ (blip to hơn Tell ở Text sounds 100%). Sửa: hạ Text sounds và thêm phím so mức tạm thời; nghe 60 / 50 / 40%, rồi 40 / 30 / 20%. Chốt **Text sounds 20%** và bỏ phím so mức.

Readout góc trên trái (dưới HUD) có dòng `Dialogue: <id> (<mode>, đã hiện/tổng) [LOCKED] | CALL: … | hits … | keys: Mouse/Jkl | Elder: …`; console ghi `[Sandbox] …` cho mỗi phím demo và `[Dialogue] …` khi thiếu câu hoặc thiếu biến.

Chuẩn bị: mở `Assets/_Project/Scenes/Sandbox/CombatSandbox.unity`, Play. Đeo tai nghe. Phím thoại: F3 chuỗi khóa H1-01..03, F4 CHOICE V2-01, F8 chế độ Elder, F9 câu bị trúng đòn S2-01/02, 4 gợi ý Tap L0-04, 5 gợi ý Tea P7-02, E / Enter sang câu (giữ 1 s bỏ câu đã đọc). Phím cũ: Q Tea, F1 nhắm mắt, F2 ép Partial, F5–F7 máu / Tea, 1/2/3 bật/tắt địch, 0 hồi tất cả.

| # | Làm gì | Mong đợi | Test | Kết quả |
|---|---|---|---|---|
| 1 | Bấm F3 | Hộp dưới đáy, tên "Master", chữ hiện dần (~40 ký tự/s), blip Master đều tay | ✔ TypewriterBlipTests, DialogueRunnerComponentTests | ✓ |
| 2 | Trong lúc F3 chạy, thử A/D, Space, chuột trái, Q | Nhân vật không đi, không nhảy, không đánh, không uống Tea; Q không phát âm báo lỗi | ✔ DialogueSequenceTests (LockYes), PlayerHealthComponentTests (ExternalLock) | ✓ |
| 3 | Bấm E khi câu còn đang hiện | Lần một hiện hết câu, lần hai sang câu sau | ✔ DialogueSequenceTests | ✓ |
| 4 | Bấm Enter, rồi Enter bên bàn phím số thay cho E | Hoạt động giống E | ✔ InputReaderLayoutTests (Enter), InputBindingTests | ✓ |
| 5 | Hết H1-03 | Hộp đóng, điều khiển mở lại ngay | ✔ DialogueRunnerComponentTests (LockingSequence) | ✓ |
| 6 | Bấm F3 lần hai, giữ E 1 s | Bỏ các câu đã đọc ở lần một, chuỗi kết thúc | ✔ DialogueSequenceTests (HoldOneSecond) | ✓ |
| 7 | Bấm F4, chọn bằng A/D rồi E; lần sau bấm chuột vào nút | Khung vàng theo lựa chọn; readout ghi "Last CHOICE: V2-01 → Sign" hoặc "Not yet" | ✔ DialogueSequenceTests (Choice_*) | ✓ |
| 8 | Bấm F4 rồi giữ E 1 s | CHOICE không bị bỏ qua | ✔ DialogueSequenceTests (NeverSkipsAChoice) | ✓ |
| 9 | Bấm F8 khi Saber Bandit đang bật | Elder (giọng trầm hơn, pitch ~0.8) nói P2-01, P2-02, tự sang câu; địch không đánh tới khi P2-02 xong | ✔ DialogueSequenceTests (Teach), Tell1StartedTests (ComboHold) | ✓ |
| 10 | Chế độ Elder bật, đứng nghe Saber | Đúng lúc Tell 1 vang, chữ "Saber!" hiện ở đáy (không hộp, viền tối), 1 blip, tắt sau ~1 s; nhân vật vẫn điều khiển được | ✔ Tell1StartedTests (Enemy_RaisesTell1WhenItSounds), DialogueSequenceTests (Call_*) | ✓ |
| 11 | Để Saber chém trúng 2 lần | Từ lần sau "Saber!" có icon `RMB` ngay sau chữ | ✔ DialogueHintTrackerTests (Hits2_IconFromSecondHit) | ✓ |
| 12 | Đỡ đúng (Parry) một đòn Saber sau khi icon đã hiện | Icon tắt hẳn, CALL vẫn tiếp tục | ✔ DialogueHintTrackerTests (Hits2_RightAnswerTurnsIconOffForGood) | ✓ |
| 13 | Bấm K (bộ J/K/L), chờ CALL có icon | Icon đổi thành `K`; bấm chuột phải thì đổi lại `RMB` | ✔ DialogueHintTrackerTests (KeyLayout_*), InputBindingTests (Label_Parry_RmbOrK) | ✓ |
| 14 | Bật Spearman (phím 2) và Dart Thrower (phím 3) khi chế độ Elder bật | "Spear!" và "Darts…" đúng binh khí; icon Dodge / Strike sau 2 lần trúng | ✔ DialogueRunnerComponentTests (Callouts_PickTheCallByResponse) | ✓ |
| 15 | CALL hiện khi hộp đang mở (F3 rồi chờ Tell 1, chế độ Elder bật) | CALL nằm ngay trên hộp, cả hai đọc được | ✔ DialogueRunnerComponentTests (CallDuringBox_BothShown) | ✓ |
| 16 | Bấm F8 lần nữa | CALL theo Tell 1 tắt, bộ đếm hits về "off" trên readout | — | ✓ |
| 17 | Để trúng một đòn rồi bấm F9 | Câu S2-01 có đúng binh khí và phía; trúng Darts thì ra S2-02 | ✔ DialogueVariablesTests | ✓ |
| 18 | Bấm 4, đứng yên 10 s | L0-04 hiện lại kèm icon `F`, rồi cứ 10 s một lần; bấm Tap thì icon tắt, không lặp nữa | ✔ DialogueHintTrackerTests (Idle10_*), DialogueRunnerComponentTests (IdleHint) | ✓ |
| 19 | Bấm 5, chờ 3 s không uống Tea | Icon `Q` hiện; uống Tea thì icon tắt | ✔ DialogueHintTrackerTests (Wait3_*) | ✓ |
| 20 | Câu TALK không khóa (4 hoặc 5) | Tự đóng sau khi hiện xong 2.5 s; vẫn đi lại được trong lúc đó | ✔ DialogueSequenceTests (TalkLockNo) | ✓ |
| 21 | **F1 nhắm mắt vẫn thấy HUD và thoại** (bấm F3 rồi F1) | Thế giới đen, thanh máu, Tea và hộp thoại vẫn hiện; địch bị choáng vẫn hiện ô trắng | ✔ CombatSandboxDialogueSceneTests (chỉ thứ tự canvas) | ✓ |
| 22 | Nghe blip khi Tell của địch đang vang | Blip không làm mất hay cắt tiếng Tell | — | ✓ |
| 23 | Bấm F3 / F8, nghe blip cùng Tell — **Text sounds 20% (chốt 10/12)** | Blip nhỏ hơn Tell rõ ràng, không che Tell (lịch sử: 100% to hơn Tell; 50%, 40%, 30% vẫn to) | ✔ TextSoundsLevelTests (mặc định 0.2, âm lượng = Text sounds × người nói) | ✓ |
| 24 | Readout | Dòng "Dialogue: H1-02 (TALK, 23/49) LOCKED \| CALL: … \| hits … \| keys: Mouse \| Elder: …" cập nhật đúng | — | ✓ |
| 25 | Các phím cũ: F1, F2, F5–F7, 0–3, H/G/C/B, Q | Vẫn chạy như DEV-07 và DEV-08 | — | ✓ |

