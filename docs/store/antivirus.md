# Sổ báo nhầm antivirus - TsuFiles

> Sổ duy nhất của repo (`.standards/docs/DISTRIBUTION_TRUST.md` mục 3.2). Phiếu: `logs/handover/20261122-AV1_bao-nham-antivirus.md`,
> `logs/handover/20261230_HD-0322.tsufiles_workflow-virustotal-va-so-bao-nham.md`.
> Quét lúc phát hành: job `virustotal` của `release.yml`. Đo lại: chạy tay `virustotal-do-lai.yml`. Cả hai dùng secret repo
> `VT_API_KEY`; tầng token: `AGENTS.md` B.1.

## 1. Kết quả theo bản

Cờ đi theo mã băm, nên mỗi bản có dòng riêng. "Ngày phân tích" là ngày VirusTotal phân tích, không phải ngày xem. Tên cũ
`tsudev-files-<ver>-win-Setup.exe`, `-win-Portable.zip` trùng mã băm với tên mới nên không ghi lại.

### 1.1. Bản đang phát hành

| Bản | Tệp | SHA-256 | Ngày phân tích | Kết quả | Hãng gắn cờ |
| --- | --- | --- | --- | --- | --- |
| 26.12.3101 | bộ cài | `2e0dc824258d257ff59978035f240622b6f6b4a7ff58e1a8af424297570d1262` | 31/12/2026 (lúc phát hành) | 0/61 | không |
| 26.12.3101 | bản di động | `076167b10fd05d1106b0b5a47a8bfce9048d2a7ad4485d164a6946aff95da13f` | 31/12/2026 (lúc phát hành) | 0/64 | không |

- [ ] Đo lại 26.12.3101 từ 03/01 đến 07/01/2027: `gh workflow run virustotal-do-lai.yml -f tag=v26.12.3101`, rồi thêm dòng vào bảng.

### 1.2. Bản đã bị thay thế

Các bản này không nộp hồ sơ nữa. Mã băm và liên kết báo cáo nằm trong ghi chú của từng Release.
Các bản tới 26.12.2602 quét bằng workflow cũ, có thể báo sạch nhầm khi VirusTotal quá tải (HD-0322); chưa thấy số nào sai.

| Bản | Kết quả lúc phát hành (bộ cài, bản di động) | Hãng gắn cờ |
| --- | --- | --- |
| 26.12.2301, 26.12.2302 (bản nháp, không phát hành), 26.12.2401, 26.12.2601, 26.12.2602 | 0/74 | không |
| 26.12.1201, 26.12.1401, 26.12.1601, 26.12.1602 | 0/73 | không |
| 26.12.1101 | bộ cài 1/73, bản di động 0/73 | Tamiza `ML:Win64/Generic.T5` (học máy); không nộp - bản bỏ |
| 2.4.1-vn.1 | xem mục 1.3 | Microsoft `Trojan:Script/Wacatac.C!ml` (học máy), đã gỡ |

26.12.1101: bộ cài `4959117d07d55af5f8aabf046bb51c2b80a30681fd69a52478b0710cab4e4d96`. Chủ dự án cho phát hành khi cờ còn (11/12/2026).

### 1.3. Bản `v2.4.1-vn.1`

| Tệp | SHA-256 | 22/11/2026 | 25/11/2026 (quét lại) |
| --- | --- | --- | --- |
| `tsudev-files-2.4.1-vn.1-osx-arm64.dmg` | `b404220289bcb5bddabefabb423a6232ce788f0a5bdce1316122bce1e0fa9127` | 1/74 Microsoft `Trojan:Script/Wacatac.C!ml` | **0/74** - cờ đã gỡ |
| `tsudev-files-2.4.1-vn.1-osx-x64.dmg` | `919caa346d47032bc8dd4dd1c61944c25b1c32540e3e1d365892ebdc8e1b261f` | 0/74 | 0/74 (kết quả 22/11) |
| `tsudev-files-2.4.1-vn.1-win-Portable.zip` | `3bd7d4e36d0db19f4be4fcd0b9e5ef30fe870b1b70fe085d028d332f18f310f0` | 0/74 | 0/74 (kết quả 22/11) |
| `tsudev-files-2.4.1-vn.1-win-Setup.exe` | `3b749a46fab5fd500633c9c9fa5f22fe68a393dd793ad8a22e893dd1aa266b6a` | 0/74 | 0/74 (kết quả 22/11) |

Gói `.tar.gz` (Linux, macOS) chưa từng được gửi lên VirusTotal (API trả `NotFoundError`).

## 2. Hồ sơ đã nộp

| Hãng | Kênh | Bản, tệp | Ngày nộp | Mã hồ sơ | Ngày đo lại | Kết quả |
| --- | --- | --- | --- | --- | --- | --- |
| Microsoft (WDSI) | wdsi/filesubmission | 2.4.1-vn.1, `osx-arm64.dmg` | không nộp | - | 25/11/2026 | 0/74, cờ học máy `!ml` tự gỡ trước khi nộp |

## 3. Quy trình cho mỗi bản phát hành

1. `release.yml` tạo Release nháp, job `virustotal` quét mọi gói và ghi bảng vào ghi chú. Có cờ, hoặc không đọc được số đếm, thì
   job đỏ và Release giữ ở nháp. Thêm dòng vào mục 1.1, chuyển bản cũ xuống mục 1.2.
   Thiếu secret `VT_API_KEY` thì job bỏ qua mà vẫn xanh, nên phải thấy bảng trong ghi chú mới coi là đã quét.
2. Tệp Windows ký sau (`build/sign-release.ps1`) đổi SHA-256 nên phải quét lại bằng tay trước khi công bố.
3. Có cờ: nộp hồ sơ trong 48 giờ theo mục 3.1 của chuẩn. Mô tả dùng để nộp: "TsuFiles - open-source offline file converter
   (desktop app + command-line tool, .NET/Avalonia, MIT)"; chạy cục bộ, mạng chỉ dùng để kiểm tra cập nhật và tải engine tùy chọn
   khi người dùng bấm.
4. Đo lại từ 3 đến 7 ngày sau khi công bố dù lúc phát hành sạch, và từ 3 đến 7 ngày sau khi nộp hồ sơ. Job đỏ khi còn cờ
   hoặc có tệp chưa đo được: đọc bảng tóm tắt, ghi tên hãng và ngày phân tích vào sổ này.
5. Quá 7 ngày hãng chưa gỡ thì nộp lại một lần; vẫn chưa gỡ thì báo chủ dự án quyết.
