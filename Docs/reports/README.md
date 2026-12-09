# Báo cáo Đồ án Tốt nghiệp — HCMUT (`Docs/reports`)

Cấu trúc thư mục LaTeX mô-đun hóa hợp nhất đầy đủ hai chuyên đề **Gameplay (Combat, Design Patterns, Behavior Tree, Map Generation, ScriptableObject)** và **Phân hệ Mạng Nhiều Người Chơi (Host-Authoritative Multiplayer)**.

## Cấu trúc thư mục

```text
reports/
├── chapters/
│   ├── Chapter1.tex    # Chương 1: Tổng quan đề tài (Overview, Lý do, Mục tiêu, Phạm vi)
│   ├── Chapter2.tex    # Chương 2: Kiến thức nền tảng
│   ├── Chapter3.tex    # Chương 3: Thiết kế hệ thống (Systematic Design)
│   ├── Chapter4.tex    # Chương 4: Hiện thực hệ thống (Behavior, Mạng & Core Loops)
│   ├── Chapter5.tex    # Chương 5: Kết quả, Kiểm thử và Đánh giá
│   └── Chapter6.tex    # Chương 6: Tổng kết
├── Images/             # Hình ảnh minh họa (logobk.png, BehaviorAgent.png, UnityBehaviorTree.png)
├── bkthesis.sty        # Gói định dạng luận văn HCMUT (XeLaTeX, header/footer, lastpage)
├── build.ps1           # Script biên dịch xelatex + bibtex và tự động dọn file tạm
├── cs.sty              # Gói macro kỹ thuật, toán học, bảng biểu và TikZ
├── main.tex            # Tệp chính (Main document)
├── refs.bib            # Cơ sở dữ liệu tài liệu tham khảo BibTeX
└── README.md           # Hướng dẫn cấu trúc và biên dịch
```
