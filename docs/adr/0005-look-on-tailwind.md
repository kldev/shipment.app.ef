# 0005. The look: design tokens on Tailwind CSS

Status: accepted (2026-10-29)

## Decision

A dark navy sidebar in both themes with grouped entries, a 56 px top bar with search and the user, a light page by
default and a dark theme, the brand blue `#1e4f8f` as the accent, Inter. The colours are tokens that feed Tailwind CSS v4
(CLI) with shadcn-style names (`apps/Shipment.Web/Styles/app.css` → `wwwroot/css/app.css`, committed, so the image needs
no Node). Icons: Lucide (`apps/Shipment.Web/tools/generate-icons.py`). UI texts in English (PRODUCT.md).
