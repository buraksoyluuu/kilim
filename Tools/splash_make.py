import cv2, numpy as np
from PIL import Image, ImageDraw, ImageFilter
SRC='/home/claude/kilim-repo/Unity/Kilim/Assets/Kilim/Art/icon_1024.png'
src=Image.open(SRC).convert('RGB'); a=np.array(src).astype(float)
H=W=1024; yy,xx=np.mgrid[0:H,0:W].astype(float)
out=np.ones((H,W),bool); out[80:910,100:1000]=False
def feats(x,y):
    r2=((x-512)**2+(y-512)**2)/512**2
    return np.stack([np.ones_like(x),(x-512)/512,(y-512)/512,r2,r2**2],-1)
F=feats(xx,yy); bg=np.zeros((H,W,3))
for c in range(3):
    coef,*_=np.linalg.lstsq(F[out],a[...,c][out],rcond=None); bg[...,c]=F@coef
mx=a[out].max(0); bg=np.minimum(bg,mx*1.02); bg=np.clip(bg,0,255)
# fine grain noise to avoid banding
bg+=np.random.RandomState(1).normal(0,1.2,bg.shape)
BLUE=np.array([18,44,108],float)
rr_=np.sqrt(((xx-512)/512)**2+((yy-490)/512)**2)
kf=np.clip((1.0-rr_)/0.38,0,1); kf=(kf*kf*(3-2*kf))[...,None]
# zemin saydam: yalnızca ortadaki ışıma (simgenin parlak mavisi) yumuşakça kaybolur; ekranın marka mavisiyle dikiş yapmaz
glowA=np.clip((1.0-rr_)/0.6,0,1); glowA=(glowA*glowA*(3-2*glowA))*0.85
base=Image.fromarray(np.clip(bg,0,255).astype('uint8')).convert('RGBA'); base.putalpha(Image.fromarray((glowA*255).astype('uint8')))
xs=[(128,384),(386,642),(646,900)]; ys=[(105,340),(343,607),(610,870)]
def rr_mask(w,h,r=30):
    m=Image.new('L',(w*4,h*4),0); ImageDraw.Draw(m).rounded_rectangle((2,2,w*4-3,h*4-3),r*4,fill=255)
    return m.resize((w,h),Image.LANCZOS)
tiles={}
for j,(y0,y1) in enumerate(ys):
    for i,(x0,x1) in enumerate(xs):
        if (i,j)==(2,2): continue
        t=src.crop((x0,y0,x1,y1))
        tiles[(i,j)]=t
# tile (2,1) covered by the floating tile corner -> mirror of (0,1) resized
t=tiles[(0,1)].transpose(Image.FLIP_LEFT_RIGHT); tiles[(2,1)]=t.resize((xs[2][1]-xs[2][0],ys[1][1]-ys[1][0]))
# tile (1,2): thread touches right edge -> mirror left half
t=tiles[(1,2)]; w,h=t.size; L=t.crop((0,0,w//2,h)); t2=t.copy(); t2.paste(L.transpose(Image.FLIP_LEFT_RIGHT),(w-w//2,0)); tiles[(1,2)]=t2
# shadows
sh=Image.new('L',(W,H),0); d=ImageDraw.Draw(sh)
for (i,j) in tiles:
    x0,x1=xs[i]; y0,y1=ys[j]; d.rounded_rectangle((x0+4,y0+14,x1+4,y1+18),32,fill=170)
sh=sh.filter(ImageFilter.GaussianBlur(14))
shadow=Image.new('RGBA',(W,H),(4,10,40,0)); shadow.putalpha(sh)
base=Image.alpha_composite(base,shadow)
for (i,j),t in tiles.items():
    x0,x1=xs[i]; y0,y1=ys[j]; w,h=x1-x0,y1-y0
    tt=t.convert('RGBA'); tt.putalpha(rr_mask(w,h)); base.alpha_composite(tt,(x0,y0))
base.save('/tmp/spl/splash_base.png')
# floating tile: de-rotate + perspective-correct
im=cv2.imread(SRC); cx,cy=814,732
M=cv2.getRotationMatrix2D((cx,cy),-30,1.0)   # opencv: positive = CCW; -30 => CW
rot=cv2.warpAffine(im,M,(1024,1024),flags=cv2.INTER_CUBIC)
cv2.imwrite('/tmp/spl/rotfull.png',rot)
rc=cv2.imread('/tmp/spl/rotfull.png')[532:932,614:1014]
srcq=np.float32([[80,66],[336,60],[340,334],[66,342]]); dst=np.float32([[0,0],[254,0],[254,260],[0,260]])
P=cv2.getPerspectiveTransform(srcq,dst)
tw=cv2.warpPerspective(rc,P,(254,260),flags=cv2.INTER_CUBIC)
t=Image.fromarray(cv2.cvtColor(tw,cv2.COLOR_BGR2RGB)).convert('RGBA'); t.putalpha(rr_mask(254,260,34))
t.save('/tmp/spl/splash_tile.png')
# preview: completed grid
done=base.copy(); done.alpha_composite(t,(646,610)); done.resize((512,512)).save('/tmp/spl/done_s.png')
base.save('/tmp/spl/splash_base.png',optimize=True)
# iOS açılış görseli = oyun içi açılışın ilk karesi (havadaki son karo simgedeki gibi 30° eğik)
st=base.copy()
tt=t.resize((int(254*1.1),int(260*1.1)),Image.LANCZOS).rotate(30,resample=Image.BICUBIC,expand=True)
st.alpha_composite(tt,(814-tt.width//2,732-tt.height//2))
bgc=Image.new('RGBA',st.size,(18,44,108,255)); bgc.alpha_composite(st); bgc.convert('RGB').save('/tmp/spl/launch_ios.png',optimize=True); st=bgc
c=Image.new('RGB',(1080,2340),(18,44,108)); c.paste(st.convert('RGB').resize((1036,1036)),(22,int(2340*0.4)-518)); c.resize((360,780)).save('/tmp/spl/prev.png')
# Marka işareti: tamamlanmış 3x3 dokuma karo kümesi, saydam zemin (mavi ekranlarda başlık logosu)
mk=Image.new('RGBA',(W,H),(0,0,0,0))
sh2=Image.new('L',(W,H),0); d2=ImageDraw.Draw(sh2)
for (i,j) in list(tiles)+[(2,2)]:
    x0,x1=xs[i]; y0,y1=ys[j]; d2.rounded_rectangle((x0+4,y0+14,x1+4,y1+18),32,fill=150)
sh2=sh2.filter(ImageFilter.GaussianBlur(14))
shl=Image.new('RGBA',(W,H),(2,8,30,0)); shl.putalpha(sh2); mk=Image.alpha_composite(mk,shl)
for (i,j),tt_ in tiles.items():
    x0,x1=xs[i]; y0,y1=ys[j]; w,h=x1-x0,y1-y0
    q=tt_.convert('RGBA'); q.putalpha(rr_mask(w,h)); mk.alpha_composite(q,(x0,y0))
mk.alpha_composite(t,(646,610))
mk.crop((100,80,930,920)).resize((512,518),Image.LANCZOS).save('/tmp/spl/brand_mark.png',optimize=True)
