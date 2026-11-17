# AUD-02: Spec nguồn âm cho Saber Bandit (đã duyệt làm mục tiêu, 17/11/2026)

Phạm vi: 14 file của AUD-02 trong `docs/audio/sfx-tracker.csv` (A001–A004, A015–A024).
Căn cứ: GDD v2 §2.4, §3.1, §3.2, §3.3, §3.4, §3.5, §3.6, §5.6; tài liệu kỹ thuật §5.3; `docs/audio/README.md`.

Quy ước trong file này:
- **[GDD]** = con số lấy thẳng từ GDD/tracker.
- **[ĐỀ XUẤT]** = GDD không ghi, đây là đề xuất của sound designer; cần user (và audio-director) duyệt, chỉnh qua playtest.
- Mọi con số là mục tiêu thiết kế (GDD §3.2: "sẽ chỉnh qua playtest").

---

## Cập nhật 17/11/2026

Các điểm dưới đây thay cho con số tương ứng ở phần sau; bộ file cuối trong `Assets/_Project/Audio/SFX/` đã được kiểm theo các con số này.

1. **Loudness.** Mục tiêu M-max ở bảng §1 không đạt được cùng lúc với mục tiêu đỉnh: âm ngắn có đỉnh cao so với năng lượng trung bình. Đỉnh là mục tiêu chính; M-max chỉ cảnh báo. M-max mới (±2 LU), đo trên bộ đề xuất: Tell 1 −22.5, Tell 2 −21, transient −21, ring −21.5, sparks −25.5, Partial −23.5, whiff −29.5 LUFS.
2. **Đỉnh của ba lớp Perfect.** Transient −3 dBFS, ring −10.5 dBFS, sparks −12 dBFS (±1.5 dB), để ba lớp phát cùng lúc vẫn dưới −1 dBFS. Chỉ hạ ring thì phải hạ hơn 6 dB, nên transient cũng hạ 2 dB.
3. **Onset.** Tell 2 cho phép tới 40 ms và whiff tới 20 ms, vì đây là âm phồng dần từ 0. Mốc thời gian của Tell 2 là đỉnh năng lượng ở 230–250 ms, không phải onset.
4. **Combo Saber Bandit.** GDD đã chốt (GD-08): một Tell báo cả combo, nhát 2 cách nhát 1 cố định 0.35 s. Điểm mở số 6 ở §5 đã đóng.
5. **Lưu ý mix (cho task mixer).** Tell 2 đạt đỉnh đúng lúc đòn trúng, nên Tell 2 + Perfect cộng lại vượt 0 dBFS khi mọi nguồn ở âm lượng đầy (đo được +1.7 dBFS). Cần chừa ít nhất 4 dB trên bus SFX hoặc hạ Tell 2 trong `CombatAudioConfig`.
6. **Tell 1 để tự nhiên (bạn chốt sau khi nghe thử).** Bản lọc xuống 200–800 Hz nghe đục và mất tiếng kim loại cạ. Trong GDD 3.2, cột dải tần của mọi đòn mô tả Tell 2, nên 200–800 Hz là dải của tiếng whoosh; GDD đã sửa để ghi rõ điều này. Mục tiêu mới của Tell 1: centroid 1.5–4 kHz, ít nhất 60% năng lượng trong 1–4 kHz, đỉnh −3 dBFS, M-max −24.5 LUFS; độ dài giữ 250–350 ms. Dòng Tell 1 ở bảng §1 và §4 không còn dùng. Cần nghe lại khi làm AUD-03: Tell 1 của Saber nay nằm cùng dải với Tell 2 của Spear (2–4 kHz), chỉ khác về độ dài và chất âm.
7. **Công cụ và file gốc.** Script đo, công thức xử lý từng file và file gốc tải về không nằm trong repo; chúng được giữ cùng thư mục với bộ ứng viên AUD-02 trên máy của người làm. Nguồn, giấy phép và các bước đã xử lý của từng file ghi ở `sfx-tracker.csv`.

---

## 0. Bối cảnh thời gian (vì sao độ dài quan trọng)

| Mốc | Thời điểm | Nguồn |
|---|---|---|
| Tell 1 (rút đao) | T − lead, lead ≥ 0.6 s | [GDD] §3.1, tracker A001 |
| Tell 2 (whoosh) | T − 0.25 s, dài ~0.4 s | [GDD] §3.1, §3.2 |
| Impact (Perfect / Partial / Trúng đòn) | T | [GDD] §3.1, §3.5 |
| Nhát 2 của Saber Bandit | T + 0.35 s; một Tell báo cả combo, nhát 2 không có Tell riêng | [GDD] §5.6, §4.2 (GD-08) |

Hệ quả cho spec:
1. Tell 2 bắt đầu ở T − 0.25 s nhưng dài 0.4 s, nên **0.15 s cuối nằm sau T** và chồng lên tiếng Perfect/Partial. → [ĐỀ XUẤT] whoosh phải **dồn đỉnh năng lượng vào đúng T** (khoảng 230–250 ms tính từ đầu file), phần sau T chỉ là đuôi tắt nhanh.
2. Với lead ngắn nhất 0.6 s, Tell 1 có 0.35 s trước khi Tell 2 bắt đầu. → [ĐỀ XUẤT] Tell 1 ≤ 350 ms.
3. Ở combo 0.35 s, Tell 2 của nhát 2 bắt đầu ở T + 0.10 s, tức là **trong lúc tiếng ngân Perfect 0.4 s còn kêu**. → [ĐỀ XUẤT] tiếng ngân phải nằm **trên 1 kHz**, để không che dải 200–800 Hz của Saber.

---

## 1. Bảng spec theo file

Định dạng chung cho mọi file [ĐỀ XUẤT; tài liệu kỹ thuật §5.3 không ghi định dạng]:
**WAV PCM, 48 kHz, 24-bit (16-bit chấp nhận), mono**, tên đúng cột `file`. Pan làm trong code (tài liệu kỹ thuật: `spatialBlend = 0`, `panStereo` đặt tay), nên file stereo sẽ bị từ chối.
Trần đỉnh chung: **không vượt −1 dBFS (true peak)**.
Loudness: GDD §3.4 chỉ có thứ tự ưu tiên, **không có số LUFS/dBFS**, nên toàn bộ cột loudness dưới đây là [ĐỀ XUẤT]. "M-max" = Momentary loudness lớn nhất (cửa sổ 400 ms, EBU R128), dung sai ±2 LU; "Peak" dung sai ±1.5 dB.

| File | Mục đích | Dải tần chính | Độ dài | Hình dạng attack/decay | Loudness | Khác các cue Saber khác ở chỗ nào |
|---|---|---|---|---|---|---|
| `sfx_saber_tell1_a.wav` (A001) | Tell 1: rút đao khỏi vỏ, báo "Saber, phía này, xa/gần" | [GDD] ~200–800 Hz (cần EQ: tiếng cạ kim loại thật rất sáng) | [ĐỀ XUẤT] 250–350 ms (≤ 350 ms) | Vào nhanh (≤ 10 ms), thân là tiếng **cạ liên tục có hạt (gritty)**, cao độ hơi đi lên; kết bằng tiếng "chách" khóa nhỏ; fade-out 30–50 ms | [ĐỀ XUẤT] Peak −3 dBFS, M-max −16 LUFS | Chỉ cue có **kết cấu cạ/rít kim loại kéo dài** (không phải gió, không phải va chạm). Không có đỉnh dồn như Tell 2. |
| `sfx_saber_tell1_b.wav` (A002) | Biến thể b của Tell 1 | như a | như a (lệch a không quá ±40 ms) | như a; nên là **lần thu/đoạn nguồn khác**, không chỉ pitch-shift (pitch ±3% đã làm ở code, [GDD] §3.2) | như a (lệch a ≤ 1 dB) | như a |
| `sfx_saber_tell2_a.wav` (A003) | Tell 2: whoosh trầm, báo "lúc nào đòn tới" | [GDD] ~200–800 Hz | [GDD] ~400 ms (chấp nhận 360–440 ms) | **Crescendo**: phồng dần từ 0, đỉnh năng lượng ở **230–250 ms** từ đầu file (= T), sau đỉnh tắt nhanh: ≤ −12 dB so với đỉnh trước 330 ms, hết ở 400 ms. **Không trượt cao độ** rõ rệt [ĐỀ XUẤT] | [ĐỀ XUẤT] Peak −3 dBFS, M-max −14 LUFS | Là tiếng **gió/khối khí**, không có kim loại. Hình "phồng lên rồi cắt" chỉ đúng vào T. Không tụt cao độ, để không lẫn với Darts (cao độ tụt là chữ ký của Darts, §3.2). |
| `sfx_saber_tell2_b.wav` (A004) | Biến thể b của Tell 2 | như a | như a; **vị trí đỉnh phải lệch a ≤ 10 ms** (timing là thông tin) | như a | như a | như a |
| `sfx_perfect_transient_a.wav` (A015) | Perfect lớp 1/3: tiếng kim loại chát "keng" | [ĐỀ XUẤT] 2–6 kHz, click rộng tới ~10 kHz, thân nhỏ 150–300 Hz | [ĐỀ XUẤT] 40–80 ms | Đỉnh trong ≤ 2 ms từ đầu file, tắt rất nhanh (−20 dB sau 40 ms). Không có ngân (ngân là lớp 2) | [ĐỀ XUẤT] Peak −1 dBFS, M-max −14 LUFS | Cue **sáng nhất và gắt nhất** trong bộ. Partial thì đục và trầm hơn; whiff không có va chạm. |
| `sfx_perfect_transient_b.wav` (A016) | Lớp 1/3, biến thể b | như a | như a | như a; khác a về âm sắc (hai lưỡi khác nhau), không chỉ pitch | như a | như a |
| `sfx_perfect_transient_c.wav` (A017) | Lớp 1/3, biến thể c | như a | như a | như a | như a | như a |
| `sfx_perfect_ring_a.wav` (A018) | Perfect lớp 2/3: tiếng ngân | [ĐỀ XUẤT] cơ bản 1–2 kHz, bồi âm tới ~5 kHz; **gần như không có năng lượng dưới 800 Hz** | [GDD] ~400 ms (chấp nhận 350–450 ms, tính đến −40 dB) | Attack 2–5 ms (để transient dẫn), decay đều dạng mũ (chuông), không sustain phẳng, không loop | [ĐỀ XUẤT] Peak −6 dBFS, M-max −18 LUFS | Chỉ Perfect có ngân ([GDD] §3.5: Partial "không có tiếng ngân"). Tiếng ngân là thứ phân biệt Perfect/Partial khi nhắm mắt. |
| `sfx_perfect_ring_b.wav` (A019) | Lớp 2/3, biến thể b | như a | như a | như a; cao độ cơ bản có thể khác a một chút, nhưng xem lưu ý chuỗi nửa cung ở §2 | như a | như a |
| `sfx_perfect_sparks.wav` (A020) | Perfect lớp 3/3: tia lửa lách tách | [ĐỀ XUẤT] 4–10 kHz | [ĐỀ XUẤT] 150–300 ms | Chuỗi 5–15 tiếng tách nhỏ ngẫu nhiên, thưa dần, không có tiếng xèo liên tục | [ĐỀ XUẤT] Peak −12 dBFS, M-max −26 LUFS | Lớp "trang trí", rất nhỏ; nằm trên mọi dải tell để không che cái gì. |
| `sfx_partial_a.wav` (A021) | Partial: "cạch" đục, ngắn, trầm hơn | [ĐỀ XUẤT] 300–1500 Hz, cắt bớt trên 3 kHz | [ĐỀ XUẤT] 80–120 ms | Đỉnh ≤ 3 ms, tắt nhanh: −30 dB trước 120 ms. **Không có ngân** [GDD] | [ĐỀ XUẤT] Peak −4 dBFS, M-max −18 LUFS | Ngắn hơn, đục hơn Perfect và không có đuôi. Khác "Trúng đòn" (AUD-04) ở chỗ **không có "bùm" dưới 150 Hz**. |
| `sfx_partial_b.wav` (A022) | Partial, biến thể b | như a | như a | như a | như a | như a |
| `sfx_whiff_a.wav` (A023) | Vung kiếm khi không có đòn | [ĐỀ XUẤT] 800–2500 Hz (gió mỏng, nhẹ) | [ĐỀ XUẤT] 150–220 ms | Phồng nhanh–tắt nhanh, đối xứng; **tiếng gió không có tông** (không huýt, không rít) | [ĐỀ XUẤT] Peak −9 dBFS, M-max −24 LUFS | Ngắn và cao hơn whoosh Saber (200–800 Hz, 400 ms), luôn pan 0, trong khi đòn địch không bao giờ ở giữa ([GDD] §3.3). Không va chạm ([GDD] §3.5). Không có tông rít, để khỏi lẫn với Spear Tell 2 (2–4 kHz, 0.15 s). |
| `sfx_whiff_b.wav` (A024) | Whiff, biến thể b | như a | như a | như a | như a | như a |

Phân biệt nhanh khi nhắm mắt (tóm tắt):
- **Tell 1** = kim loại **cạ** (kéo dài, có hạt) · **Tell 2** = **gió trầm phồng lên** · **Perfect** = **chát + ngân** · **Partial** = **cạch cụt** · **Whiff** = **gió mỏng, ngắn, ở giữa**.
- Khác nhau cùng lúc ở dải tần, độ dài và hình dạng, đúng nguyên tắc GDD §3.2 ("không chỉ một yếu tố").

---

## 2. Perfect "keng": 3 lớp

| Lớp | File | Là gì | Dải tần | Độ dài | Đặt trong thời gian |
|---|---|---|---|---|---|
| 1. Transient | `sfx_perfect_transient_{a,b,c}` | Hai lưỡi thép đập nhau: click gắt + chút thân | 2–6 kHz chính, click tới ~10 kHz; thân 150–300 Hz thấp hơn lớp chính ≥ 10 dB | 40–80 ms | Phát đúng ở T (0 ms) |
| 2. Ring | `sfx_perfect_ring_{a,b}` | Lưỡi thép rung ngân sau va chạm | Cơ bản 1–2 kHz, bồi âm tới ~5 kHz; < 800 Hz bị cắt | ~400 ms | 0–5 ms sau transient (để transient "dẫn") |
| 3. Sparks | `sfx_perfect_sparks` | Tia lửa lách tách | 4–10 kHz | 150–300 ms | 10–30 ms sau transient |

Cách ghép:
- Mỗi lần Perfect: chọn ngẫu nhiên 1 transient (a/b/c) + 1 ring (a/b) + sparks → đủ "3 biến thể ngẫu nhiên" của [GDD] §3.5 (thực tế 6 tổ hợp).
- Mọi file đều **bắt đầu ngay tại onset** (không có khoảng lặng đầu), để độ lệch giữa các lớp do code quyết định, không do file.
- **Kiểm tra tổng**: ghép 3 lớp ở mức đã chuẩn hóa không được vượt −1 dBFS. Nếu vượt, hạ ring/sparks, không hạ transient.
- **Pitch**: [GDD] §3.5 cho chuỗi Perfect cao dần nửa cung (code). [ĐỀ XUẤT] **không** áp thêm lệch ngẫu nhiên ±3% cho Perfect, vì ±3% đã gần bằng nửa cung (~5.9%) và sẽ làm mờ thông tin "chuỗi đang lên". Biến thể đến từ việc chọn file.
- **Rủi ro cần audio-director quyết**: sau ~4 Perfect liên tiếp, ring 1–2 kHz bị đẩy lên ~1.3–2.5 kHz, bắt đầu chạm dải Spear Tell 2 (2–4 kHz). GDD không có trần cho chuỗi. [ĐỀ XUẤT] giới hạn chuỗi ở +4 nửa cung.
- Không thêm lớp "low body" riêng: GDD chỉ định 3 lớp, và Partial phải là cue "trầm hơn". Nếu cần độ nặng, để thân 150–300 Hz nhỏ nằm trong file transient như trên.

---

## 3. Từ khóa tìm kiếm (tiếng Anh) và công thức tự làm

Nơi tìm (theo README): freesound.org (lọc **Creative Commons 0**), kenney.nl (CC0), opengameart.org (lọc CC0), Sonniss GDC bundle (giấy phép riêng), pixabay.com/sound-effects (Pixabay Content License). Ghi giấy phép ngay lúc tải; **không dùng CC BY-NC / CC BY-SA**.

| File | Từ khóa | Tự làm nếu không có |
|---|---|---|
| Tell 1 (A001–A002) | `sword unsheathe`, `katana draw`, `blade scrape`, `metal scrape short`, `sheath draw` | Thước kim loại cạ mép bàn gỗ (tài liệu kỹ thuật §5.3), kéo nhanh ~0.3 s, kết bằng cú khựng tay. Thu 6–10 lần, chọn 2. EQ: low-pass ~2.5 kHz, tăng nhẹ 300–600 Hz để dồn vào 200–800 Hz. |
| Tell 2 (A003–A004) | `heavy sword swing`, `whoosh low`, `swoosh deep`, `staff swing`, `cloth whoosh heavy` | Que tre/cán chổi quất gió gần mic (tài liệu kỹ thuật §5.3), quất chậm và mạnh. Cắt sao cho đỉnh rơi vào 230–250 ms; low-pass ~1 kHz, high-pass ~120 Hz. Tránh bản có Doppler tụt cao độ rõ. |
| Perfect transient (A015–A017) | `sword clash`, `metal clang`, `blade hit metal`, `parry`, `sword impact` | Gõ hai con dao/muỗng inox hoặc dao vào thanh sắt, mic gần. Cắt lấy 40–80 ms đầu, fade-out nhanh. Ba lần gõ khác vật = 3 biến thể. |
| Perfect ring (A018–A019) | `metal ring`, `sword ring`, `blade resonance`, `singing bowl hit short`, `metal ping` | Treo con dao/thước thép bằng dây, gõ nhẹ, lấy phần ngân sau va chạm (bỏ transient). High-pass ~800 Hz. Hoặc chuông/ly kim loại, cắt còn ~400 ms. |
| Perfect sparks (A020) | `sparks crackle`, `electric spark short`, `crackle`, `grinder sparks`, `firework crackle` | Bóp/vò giấy bóng kính hoặc rắc muối hạt lên khay kim loại, high-pass ~4 kHz, giữ 150–300 ms. |
| Partial (A021–A022) | `sword block dull`, `wood clack`, `blocked hit`, `muted metal hit`, `shield block` | Gõ dao vào thớt gỗ dày hoặc gõ thanh sắt có quấn vải. Low-pass ~3 kHz, cắt ≤ 120 ms, chặn hết đuôi ngân. |
| Whiff (A023–A024) | `light sword swing`, `whoosh short`, `swish`, `quick swoosh`, `air swipe` | Quất nhanh một thanh mảnh (đũa, dây cáp sạc) gần mic. High-pass ~600 Hz, cắt 150–220 ms. Bỏ bản có tiếng huýt. |

Mẹo thu ở nhà: điện thoại cũng được, đặt cách nguồn 15–30 cm, phòng có rèm/chăn để giảm vang; thu nhiều lần; xuất mono. Phần mềm miễn phí: Audacity (EQ, cắt, normalize, xuất WAV 48 kHz/24-bit mono).

---

## 4. Checklist Claude dùng để kiểm tra file nộp

Công cụ dự kiến: `ffprobe` (định dạng), `ffmpeg -af astats` / `ebur128` (peak, loudness), script Python đọc WAV để tính độ dài, phổ, centroid. Kết quả là quan sát số liệu + Đạt/Không đạt theo ngưỡng dưới đây; user quyết định cuối.

**A. Định dạng (mọi file)**
- [ ] Tên file khớp đúng cột `file` của tracker.
- [ ] WAV PCM, sample rate 48 000 Hz (44 100 Hz: cảnh báo, không chặn).
- [ ] Bit depth 24 hoặc 16.
- [ ] Mono (1 kênh).

**B. Cắt lặng và mức (mọi file)**
- [ ] Onset (mẫu đầu tiên vượt −40 dBFS) nằm trong **≤ 5 ms** từ đầu file (quan trọng cho PlayScheduled).
- [ ] Đuôi: sau khi tín hiệu xuống dưới −60 dBFS không còn quá 20 ms lặng.
- [ ] Không có DC offset (trung bình mẫu < 0.001).
- [ ] True peak ≤ −1 dBFS; peak trong dung sai ±1.5 dB của mục tiêu ở bảng §1.
- [ ] M-max trong dung sai ±2 LU của mục tiêu.
- [ ] Không clip (không có ≥ 3 mẫu liên tiếp ở 0 dBFS).

**C. Độ dài (đo từ onset đến lúc tắt dưới −40 dB so với đỉnh)**

| File | Ngưỡng |
|---|---|
| Tell 1 a/b | 250–350 ms |
| Tell 2 a/b | 360–440 ms; đỉnh năng lượng (RMS 10 ms) ở 230–250 ms; a và b lệch đỉnh ≤ 10 ms |
| Perfect transient a/b/c | 40–80 ms |
| Perfect ring a/b | 350–450 ms |
| Perfect sparks | 150–300 ms |
| Partial a/b | 80–120 ms |
| Whiff a/b | 150–220 ms |

**D. Phổ (spectral centroid trung bình có trọng số năng lượng, và tỉ lệ năng lượng trong dải)**

| File | Centroid | Năng lượng trong dải chính |
|---|---|---|
| Tell 1 | 350–1000 Hz | ≥ 50% trong 200–800 Hz |
| Tell 2 | 250–700 Hz | ≥ 60% trong 200–800 Hz |
| Perfect transient | 2–5 kHz | ≥ 50% trong 2–10 kHz |
| Perfect ring | 1.2–3 kHz | ≤ 10% dưới 800 Hz |
| Perfect sparks | 4–8 kHz | ≥ 60% trên 4 kHz |
| Partial | 500–1500 Hz | ≤ 15% trên 3 kHz; ≤ 10% dưới 150 Hz |
| Whiff | 900–2500 Hz | ≤ 15% dưới 400 Hz; không có đỉnh tông hẹp (đỉnh phổ không cao hơn nền > 15 dB) |

**E. Quan hệ giữa các file**
- [ ] Partial: centroid thấp hơn Perfect transient; năng lượng sau 150 ms < −40 dB (không ngân).
- [ ] Tell 2: không trượt cao độ (centroid đầu và cuối file không chênh quá 30%).
- [ ] Biến thể a/b (/c): độ dài lệch ≤ 40 ms, mức lệch ≤ 1 dB, nhưng **không giống hệt** (tương quan dạng sóng < 0.95, tức không phải cùng file đổi pitch).
- [ ] Ghép thử Perfect (transient + ring + sparks theo §2): tổng ≤ −1 dBFS.

**F. Giấy phép (tracker, user tự điền)**
- [ ] `source`, `license`, `author`, `url` đã điền (với `Tự thu`: `license` = `Tự thu`, `author` = người thu, `url` trống được).
- [ ] Giấy phép là CC0, Tự thu, Sonniss (ghi năm bundle) hoặc Pixabay Content License; nếu CC BY thì đã có `author` + `url`.
- [ ] Không phải CC BY-NC / CC BY-SA.
- [ ] `status` đã chuyển sang `Đã chọn` hoặc `Đã chỉnh`.

Không tự động hóa được (user nghe bằng tai nghe): nghe Tell 1 → Tell 2 → Perfect ghép theo lịch T − 0.6 / T − 0.25 / T, và combo 0.5 s rồi 0.35 s; xác nhận nhắm mắt vẫn phân biệt được 5 cue.

---

## 5. Chỗ GDD còn thiếu, cần quyết

1. **Loudness**: GDD §3.4 không có số LUFS/dBFS → mọi mục tiêu loudness ở §1 là đề xuất.
2. **Định dạng file**: tài liệu kỹ thuật §5.3 không ghi sample rate/bit depth/mono → đề xuất 48 kHz/24-bit/mono.
3. **Dải tần và độ dài của Perfect transient, sparks, Partial, whiff**: GDD chỉ có mô tả chữ (và ring ~0.4 s).
4. **Tell 2 kéo qua T 0.15 s** (bắt đầu T − 0.25 s, dài 0.4 s): đề xuất đặt đỉnh ở T, tắt nhanh sau đó.
5. **Độ dài Tell 1**: GDD không ghi; đề xuất ≤ 350 ms theo lead tối thiểu 0.6 s ở tracker (§5.5 GDD có sơ đồ lead time nhưng không xuất được, cần số thật).
6. **Combo 2 nhát**: GDD §5.6 không nói nhát 2 có phát lại Tell 1 hay chỉ Tell 2; cần game-designer trả lời (ảnh hưởng tới việc Tell 1 có cần ngắn hơn nữa không).
7. **Trần chuỗi nửa cung của Perfect** và việc Perfect có lệch ±3% không: đề xuất không lệch ngẫu nhiên, trần +4 nửa cung.
8. **Ghi chú cho programmer (không thuộc AUD-02)**: để PlayScheduled chính xác, các file tell/result nên import với Load Type "Decompress On Load" và Preload Audio Data; thư mục đích là `Assets/_Project/Audio/` (README) hay `Audio/SFX/` (tài liệu kỹ thuật §2.3) cần thống nhất.
