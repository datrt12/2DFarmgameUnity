from pathlib import Path
from pdf2image import convert_from_path
from PIL import Image,ImageDraw
import subprocess,json
out=Path(__file__).parent/'render'
poppler=r'C:/Users/ADMIN/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/poppler/Library/bin'
pages=convert_from_path(out/'report.pdf',dpi=130,poppler_path=poppler)
for i,p in enumerate(pages,1):p.save(out/f'page-{i}.png')
for start in range(0,len(pages),6):
    sheet=Image.new('RGB',(1200,1720),'#d9d9d9');d=ImageDraw.Draw(sheet)
    for j,p in enumerate(pages[start:start+6]):
        p=p.copy();p.thumbnail((590,810));x=(j%2)*600;y=(j//2)*570
        p.thumbnail((590,540));sheet.paste(p,(x,y+24));d.text((x+8,y+5),f'PAGE {start+j+1}',fill='black')
    sheet.save(out/f'contact-{start//6+1}.jpg')
from pypdf import PdfReader
text='\f'.join(p.extract_text() for p in PdfReader(out/'report.pdf').pages)
(out/'report.txt').write_text(text,encoding='utf-8')
for i,p in enumerate(text.split('\f'),1):
    if p.strip():print(i,'chars',len(p),'lines',len(p.splitlines()),'end',repr(p.strip().splitlines()[-2:]))
