"""Generate the placeholder images the sample content points at.

Usage: python3 tools/make_placeholder_images.py [image_dir]

Writes flat gradients with a few shapes (no photographs) into wwwroot/img and the
favicon next to it. Needs Pillow. Run tools/make_image_variants.py afterwards to refresh the
AVIF copies and the manifest.
"""
import os
import sys

from PIL import Image, ImageDraw

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join("src", "ContentBackend.Web", "wwwroot", "img")
os.makedirs(out + '/products', exist_ok=True)

def grad(w,h,c1,c2):
    im=Image.new('RGB',(w,h),c1)
    px=im.load()
    for y in range(h):
        t=y/(h-1)
        c=tuple(int(c1[i]+(c2[i]-c1[i])*t) for i in range(3))
        for x in range(w):
            px[x,y]=c
    return im

def save(im,path,**kw):
    im.save(out+'/'+path,optimize=True,**kw)

# hero: soft sand to clay gradient with circles
im=grad(1600,900,(226,214,196),(176,140,112)); d=ImageDraw.Draw(im)
d.ellipse((980,160,1420,600),fill=(196,160,128)); d.ellipse((1120,300,1560,740),fill=(158,120,94))
d.rectangle((0,760,1600,900),fill=(120,92,72))
save(im,'hero.png')
im=grad(1600,800,(214,220,214),(150,164,156)); d=ImageDraw.Draw(im)
d.rectangle((260,300,700,800),fill=(118,134,128)); d.ellipse((860,180,1260,580),fill=(176,190,182))
save(im,'about.png')
im=grad(1600,900,(60,56,54),(140,98,70)); d=ImageDraw.Draw(im)
d.rectangle((520,220,1080,900),fill=(36,34,34)); d.rectangle((600,300,1000,900),fill=(214,120,48))
save(im,'cover.png')
im=grad(1600,600,(200,190,178),(150,136,122)); d=ImageDraw.Draw(im)
for i in range(6): d.ellipse((120+i*240,200,300+i*240,380),fill=(176,160,144))
save(im,'banner.png')
# logos
for name,bg,fg in (('logo-light',None,(246,242,234)),('logo-dark',None,(48,44,42))):
    im=Image.new('RGBA',(400,110),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.ellipse((10,15,90,95),outline=fg,width=6); d.rectangle((110,48,380,62),fill=fg)
    save(im,name+'.png')
im=Image.new('RGB',(64,64),(176,140,112)); d=ImageDraw.Draw(im); d.ellipse((14,14,50,50),fill=(246,242,234))
save(im,'../favicon.png')
# products
specs=[('mug',(238,232,222),(214,204,190),'mug'),('bowl',(222,228,226),(190,200,196),'bowl'),('vase',(232,226,214),(196,184,160),'vase'),('set',(228,224,230),(196,190,204),'set')]
for n,c1,c2,k in specs:
    im=grad(800,1000,c1,c2); d=ImageDraw.Draw(im)
    if k=='mug':
        d.rectangle((260,380,540,700),fill=(246,244,240)); d.arc((500,430,640,620),270,90,fill=(246,244,240),width=24)
    elif k=='bowl':
        d.pieslice((140,360,660,800),0,180,fill=(246,244,240))
    elif k=='vase':
        d.polygon([(330,200),(470,200),(450,360),(560,760),(240,760),(350,360)],fill=(246,244,240))
    else:
        for i in range(3): d.ellipse((160,260+i*180,640,420+i*180),fill=(246,244,240),outline=(200,196,190),width=4)
    save(im,'products/%s.png'%n)
