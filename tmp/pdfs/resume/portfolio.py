import pymupdf as f
from pathlib import Path
path=Path('output/pdf/Резюме Елена Славина — блоки.pdf')
src=f.open(path); d=f.open(path)
d[4].add_redact_annot(f.Rect(175,402,560,725),fill=(1,1,1)); d[4].apply_redactions(images=2,graphics=2)
d.delete_page(5); p=d.new_page(width=612,height=792)
scale=1.25; y=72
for n,clip in [(4,f.Rect(187,407,541,708)),(5,f.Rect(187,96,541,285))]:
 dest=f.Rect(72,y,72+clip.width*scale,y+clip.height*scale)
 p.show_pdf_page(dest,src,n,clip=clip)
 for l in src[n].get_links():
  if clip.contains(l['from']) and l.get('uri'):
   r=l['from']; r=f.Rect(72+(r.x0-clip.x0)*scale,y+(r.y0-clip.y0)*scale,72+(r.x1-clip.x0)*scale,y+(r.y1-clip.y0)*scale)
   p.insert_link({'kind':f.LINK_URI,'from':r,'uri':l['uri']})
 y=dest.y1
p.insert_font(fontname='AR',fontfile='C:/Windows/Fonts/arial.ttf')
p.insert_text((27,762),'Елена Славина',fontname='AR',fontsize=7); p.insert_text((580,762),'6',fontname='AR',fontsize=7)
new=path.with_suffix('.tmp.pdf'); d.save(new,garbage=4,deflate=True); d.close(); src.close(); new.replace(path)
d=f.open(path)
assert 'Портфолио' not in d[4].get_text()
assert len(set(l['uri'] for l in d[5].get_links()))==9
assert len(d[4].get_links())==4
for i in [4,5]: d[i].get_pixmap(matrix=f.Matrix(1.3,1.3)).save(f'tmp/pdfs/resume/portfolio-{i+1}.png')
print('Verified: 9 project links; portfolio on page 6')
