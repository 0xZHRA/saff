# Fonts

Tajawal by Boutros Fonts, under the SIL Open Font License 1.1 (see `OFL.txt`).

These two files are cut down to what the app draws (Arabic letters, digits, basic punctuation), which takes them from 122 KB to 52 KB.
The originals are at https://fonts.google.com/specimen/Tajawal. To make them again (needs Python and `pip install fonttools`):

```
pyftsubset Tajawal-Medium.ttf --unicodes=U+0020-003A,U+00B7,U+0621-063A,U+0640-0652 --layout-features=* --name-IDs=* --notdef-outline --output-file=out.ttf
```
