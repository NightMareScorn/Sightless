# Bảng theo dõi âm thanh (AUD-01)

`sfx-tracker.csv` liệt kê mọi file âm thanh của bản MVP: 91 SFX P0, 3 SFX P1 và
8 BGM (102 dòng). Bảng lấy từ tài liệu kỹ thuật 5.3 và GDD 3.2, 3.5, 3.6, cộng
tiếng rút kiếm theo change log GDD v2.0.1. Đây cũng là nguồn cho màn Credits ở S8
(PM-04).

Mở bằng Excel hoặc Google Sheets. File là UTF-8 có BOM nên tiếng Việt hiện đúng.
Khi lưu, giữ định dạng CSV.

## Các cột

| Cột | Ý nghĩa |
|---|---|
| `id` | Mã dòng cố định (`A001`…). Xóa dòng thì không dùng lại mã đó. |
| `file` | Tên file cuối cùng trong `Assets/_Project/Audio/` (tiền tố `sfx_` / `amb_` / `bgm_`, snake_case; `_a`, `_b` là biến thể ngẫu nhiên). |
| `group` | `tell`, `result`, `presence`, `player`, `echo`, `blip`, `boss`, `ambience`, `ui`, `bgm`. |
| `description` | Âm đó là gì. |
| `spec` | Mục tiêu thiết kế từ GDD: dải tần, độ dài, luật cao độ, pan. Là mục tiêu, chỉnh qua playtest. |
| `priority` | `P0` cần để chơi hết game; `P1` chỉ làm nếu còn giờ. |
| `task` | Task AUD làm ra file này. Trống = chưa có task (xem `notes`). |
| `status` | `Chưa tìm` → `Đã chọn` (đã chọn nguồn) → `Đã chỉnh` (đã cắt, chuẩn hóa, đối chiếu `spec`) → `Trong game` (đã import và nghe trong scene). |
| `source` | Trang tải về, hoặc `Tự thu` (tự thu foley). |
| `license` | Giấy phép chính xác của file này, ví dụ `CC0 1.0`, `CC BY 4.0`, `Sonniss GDC bundle licence`, `Tự thu`. |
| `author` | Tên tác giả đúng như giấy phép yêu cầu ghi. |
| `url` | Trang đã tải file. |
| `notes` | Ghi chú khác: ý tưởng foley, task còn thiếu, đã chỉnh gì. |

## Quy tắc giấy phép

1. Ưu tiên **CC0** hoặc **tự thu**: không cần ghi công, không có rủi ro.
2. **CC BY** chỉ dùng khi đã điền `author` và `url`, vì màn Credits phải ghi tên.
   **Không dùng CC BY-NC hay CC BY-SA**: build được chia sẻ, điều khoản NC và SA
   dễ gây rắc rối cho một bản game.
3. Ghi giấy phép **ngay lúc tải**, lấy từ trang của chính file đó. Giấy phép chung
   của trang web là chưa đủ: trên Freesound và OpenGameArt, mỗi file có giấy phép riêng.
4. File tải về để trong `Assets/ThirdParty/` cho tới khi chỉnh; bản đã chỉnh xuất
   vào `Assets/_Project/Audio/` theo tên ở cột `file`.

## Tìm âm ở đâu

Đây là điểm khởi đầu; kiểm tra trang giấy phép của từng file trước khi dùng.

| Nguồn | Giấy phép | Ghi chú |
|---|---|---|
| freesound.org | Theo từng file; lọc **Creative Commons 0** | Kho lớn nhất; tìm bằng tiếng Anh (`sword unsheathe`, `whoosh`, `metal clang`). |
| kenney.nl (gói audio) | CC0 | Âm UI và va chạm gọn, sạch. |
| opengameart.org | Theo từng file; lọc **CC0** | Chất lượng không đều. |
| Sonniss GDC Game Audio Bundle | Royalty-free, giấy phép riêng (không phải CC0) | Kho chuyên nghiệp lớn; ghi năm của bundle và giấy phép vào `license`. |
| pixabay.com/sound-effects | Pixabay Content License (không phải CC0) | Ghi đúng tên giấy phép này. |
| Tự thu foley | `Tự thu` | Ý tưởng từ tài liệu kỹ thuật 5.3: thước kim loại cạ mép bàn (rút đao), que tre quất gió (whoosh), chùm chìa khóa (Darts), gõ hộp gỗ (blip của Master). |

## Một âm được coi là xong khi (Definition of Done, Audio)

- Đúng cột `spec` (dải tần, độ dài, luật cao độ).
- Đã điền `source`, `license`, `author`, `url`.
- Đã nghe bằng tai nghe, đúng trái/phải.
