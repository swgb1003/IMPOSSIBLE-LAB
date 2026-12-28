# 脚の写真を、形の脚の輪郭に行ごとに合わせる。 legs.py 名前 写真 出力 [1=横向き]
import numpy as np, cv2, sys, warp
from scipy.ndimage import gaussian_filter1d as gf
name,img,out=sys.argv[1:4]; one=len(sys.argv)>4; im=cv2.imread(img); W=im.shape[0]; L=warp.model_labels(name,W); mm=warp.big(L==2,1 if one else 1); pm=warp.big(warp.cloth(im),1)
def crotch(m):  # 股の高さと位置
    c=m.shape[1]//2; best=None
    for y in range(int(W*.08),int(W*.7)):
        x=np.where(m[y])[0]; g=np.where(np.diff(x)>3)[0]
        if len(g):
            j=g[np.argmax(x[g+1]-x[g])]; r=m[y:y+25].any(0)
            if all((np.diff(np.where(m[y+k])[0])>3).any() for k in range(1,20)): return y,(x[j]+x[j+1])/2
def prof(m,cy,cx):  # 行ごとの 外左・中・外右（股の下は 左脚の両端・右脚の両端）
    E=np.full((W,4),np.nan)
    for y in range(W):
        x=np.where(m[y])[0]
        if len(x)<4: continue
        if one: E[y]=(x[0],(x[0]+x[-1])/2,(x[0]+x[-1])/2,x[-1]); continue
        if y<=cy: E[y]=(x[0],cx,cx,x[-1])
        else:
            d=np.diff(x); g=np.where(d>3)[0]
            if len(g): j=g[np.argmax(d[g])]; E[y]=(x[0],x[j],x[j+1],x[-1])
    return E
def hem(m,a,b):  # すその線（列→高さ）
    xs=np.arange(int(a+(b-a)*.12),int(b-(b-a)*.12)); ys=np.array([np.where(m[:,x])[0].max() for x in xs]); c=np.polyfit(xs,ys,1); e=np.abs(np.polyval(c,xs)-ys); c=np.polyfit(xs[e<=np.percentile(e,75)],ys[e<=np.percentile(e,75)],1); return c
yy,xx=np.mgrid[0:W,0:W].astype(np.float32); MX=xx.copy(); MY=yy.copy()
cm=(int(W*.3),W/2) if one else crotch(mm); cp=(int(W*.3),W/2) if one else crotch(pm); print('股',cm,cp); Em,Ep=prof(mm,*cm),prof(pm,*cp)
def clean(E):
    y=np.arange(W)
    for k in range(4):
        q=E[:,k]; ok=~np.isnan(q); q=np.interp(y,y[ok],q[ok]); E[:,k]=gf(q,2.)
    return E
def leg(k):  # k=0 画面の左の脚 2 右の脚
    M=mm.copy(); Q=pm.copy()
    if not one: M[:cm[0]+20]=0; Q[:cp[0]+20]=0
    c0,c1=int(cm[1]),int(cp[1])
    if not one:
        if k==0: M[:,c0:]=0; Q[:,c1:]=0
        else: M[:,:c0]=0; Q[:,:c1]=0
    l=np.where(M.any(0))[0]; r=np.where(Q.any(0))[0]; low=lambda m:np.where(m[int(np.where(m.any(1))[0].max()-W*.05)])[0]; a,b=low(M)[[0,-1]]; c,d=low(Q)[[0,-1]]; return (hem(M,a,b),a,b),(hem(Q,c,d),c,d)
Hm=[leg(0),leg(2)]; Em,Ep=clean(Em),clean(Ep)
for side in(0,1):
    k=side*2; (hm,a,b),(hp,c,d)=Hm[side]; em0,em1=Em[:,k],Em[:,k+1]; ep0,ep1=Ep[:,k],Ep[:,k+1]
    u=(xx-em0[:,None])/np.maximum(em1-em0,1)[:,None]; uc=np.clip(u,0,1); ym=np.polyval(hm,a+(b-a)*uc); yp=np.polyval(hp,c+(d-c)*uc)
    t0=cm[0]; t1=cp[0]; sy=np.where(yy<t0,yy*t1/t0,t1+(yy-t0)*(yp-t1)/np.maximum(ym-t0,1)); i0=np.interp(sy,np.arange(W),ep0); i1=np.interp(sy,np.arange(W),ep1); sx=i0+u*(i1-i0)
    mid=Em[:,1:3].mean(1)[:,None]; m=(xx<mid) if side==0 else (xx>=mid); MX=np.where(m,sx,MX); MY=np.where(m,sy,MY)
o=cv2.remap(im,MX.astype(np.float32),MY.astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REFLECT); cv2.imwrite(out,o); v=o.copy()
for j in(1,2,3): v[cv2.morphologyEx((L==j).astype(np.uint8),cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(0,255,255)
q=im.copy(); q[cv2.morphologyEx(pm,cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(255,0,255); cv2.imwrite(out[:-4]+'_v.jpg',np.hstack([q,v]))
