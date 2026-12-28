# 体の写真（輪郭に合わせ済み bv/w_*.png）→ 服の色・面の向きの画像。 suit.py R
import numpy as np, cv2, sys, os, ras, skin, bodybake as bb, warp
from headbake import mband, fill
R=int(sys.argv[1]); r_=R/2048; N='male_casualsuit01'; LW=np.array([.07,.72,.21]); G=lambda x,s:cv2.GaussianBlur(x.astype(np.float32),(0,0),max(.5,s*r_))
i,b=bb.uvr(N,R); P=bb.P; U=P[N+'/uv'].mean(1); X=ras.interp(i,b,P[N+'/v'][P[N+'/t']]); u=(np.arange(R)+.5)/R; pants=np.zeros((R,R),bool); pants[:,(u>.34)&(u<.72)]=True; ins=i>=0
low=(u<.34)[None]&((1-u)>.69)[:,None]; isl={'shirt':ins&~pants&~low,'pants':ins&pants}
src=cv2.resize(cv2.imread('src/male_casualsuit01_diffuse.png'),(R,R),interpolation=cv2.INTER_AREA).astype(np.float32); nrm=cv2.resize(cv2.imread('src/male_casualsuit01_normal.png'),(R,R),interpolation=cv2.INTER_AREA)
# 目標の色（BGR）：シャツは顔の写真の紺、ズボンは濃い藍
TG={'shirt':np.array([80.,56.,45.]),'pants':np.array([82.,62.,50.])}; SATk={'shirt':.30,'pants':.45}
names=['front_up','back_up','front_lo','back_lo','left_up','left_lo']; ims={}
for n in names:
    f=f'bv/w_{n}.png'
    if os.path.exists(f): ims[n]=cv2.imread(f)
for n in('left_up','left_lo'):
    if n in ims: ims[n.replace('left','right')]=ims[n][:,::-1].copy()
MIR={}
for n in('front_up','back_up'):
    if n in ims: MIR[n]=1
def lab(n,im):
    r=lab0(n,im)
    if n in('left_up','right_up'): W=im.shape[0]; r['shirt'][int(W*.81):]=0; r['pants'][:]=0 # n=='left_up'
    return r
def lab0(n,im):  # 写真の中のシャツ・ズボン（形の側の区分を少し縮める）
    W=im.shape[0]; L=warp.model_labels(n,W); f=lambda m:cv2.erode(m.astype(np.uint8),np.ones((5,5))); hsv=im.astype(np.float32); blue=hsv[...,0]-hsv[...,2]; lum=hsv.mean(-1); bg=(lum>150)|((lum>95)&(blue<18)); sk=(blue<-22)&(lum>60); 
    k_,l_,st,_=cv2.connectedComponentsWithStats((bg|sk).astype(np.uint8)); big=np.isin(l_,[j for j in range(1,k_) if st[j,4]>1200]); bad=cv2.dilate(big.astype(np.uint8),np.ones((5,5)))
    return {'shirt':f(L==1)*(bad==0),'pants':f(L==2)*(cv2.dilate(cv2.morphologyEx(sk.astype(np.uint8),cv2.MORPH_OPEN,np.ones((5,5))),np.ones((21,21)))==0)*(cv2.dilate((lum>165).astype(np.uint8),np.ones((3,3)))==0)}
out=np.zeros((R,R,3),np.float32); cov=np.zeros((R,R),np.float32); hg=np.zeros((R,R),np.float32)
iall,ball,O=bb.bake(N,ims,R,(i,b),k0=.12); C=dict(zip(ims,O)); CM=dict(zip(MIR,bb.bake(N,{n:ims[n][:,::-1].copy() for n in MIR},R,(i,b),k0=.12)[2])); LB={n:lab(n,im) for n,im in ims.items()}
for part,m in isl.items():
    cs=[];ws=[]; ts=np.log(skin.s2l(TG[part])); tl=ts@LW
    for n,(c,w) in list(C.items())+[(n+'~',v) for n,v in CM.items()]:
        mir=n.endswith('~'); n=n.rstrip('~'); W=ims[n].shape[0]; q,_=bb.px(X,n,W); l=cv2.remap((LB[n][part][:,::-1] if mir else LB[n][part]).astype(np.float32),(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR); w=w*np.clip(l*2-1,0,1)*m
        if part=='pants': w=w*np.clip((X[...,2]-.112)/.018,0,1)*(np.clip((.915-X[...,2])/.03,0,1) if n.endswith('lo') else np.clip((X[...,2]-.862)/.03,0,1))
        if part=='shirt' and n.startswith(('left','right')): w=w*.6
        if mir: w=w*(.35 if part=='shirt' else 0)
        if (w>.05).sum()<500: continue
        lg=np.log(np.maximum(skin.s2l(c),1.5e-3)); y=lg@LW; ch=lg-y[...,None]; vd=(w>.05).astype(np.float32); md=np.median(y[w>.2]); mc=np.median(ch[w>.2],0)
        lo=G(np.clip(y-md,-3,1.2)*vd,45)/np.maximum(G(vd,45),1e-2); y2=(y-md)-lo*(.8 if part=='shirt' else .5); y2=np.clip(y2,-1.5,1.6); y2=np.where(y2<0,y2*.72,y2*.8); y2=np.where(y2<0,-.62*np.tanh(-y2/.62),y2) if part=='shirt' else y2
        ch2=(ch-mc)*SATk[part]+(ts-tl); cs.append(skin.l2s(np.exp(ch2+(y2+tl)[...,None]))); w=w*(np.exp(-(np.minimum(lo+.35,0)/.35)**2)*.95+.05 if part=='shirt' else 1); ws.append(w.astype(np.float32)); print(part,n+('~' if mir else ''),'中央の色',skin.l2s(np.exp(mc+md)).round(),'割合',round(float((w>.05).sum()/m.sum()),2))
    if not cs: continue
    pw=[w**2.5 for w in ws]; s=sum(ws); ok=(s>.02)&m; a=mband(cs,pw,5)
    # 写真の無い所：元の画像の色を合わせる
    lg=np.log(np.maximum(skin.s2l(src),1.5e-3)); y=lg@LW; md=np.median(y[m]); mc=np.median((lg-y[...,None])[m],0); fb=skin.l2s(np.exp((lg-y[...,None]-mc)*.5+(ts-tl)+((y-md)*.8+tl)[...,None]))
    # 色の段差が出ないように、低い成分は写真に合わせる
    la=G(np.where(ok[...,None],a,0),40)/np.maximum(G(ok,40),1e-3)[...,None]; la=np.clip(la,TG[part]*.72,TG[part]*1.3); lf=G(np.where(m[...,None],fb,0),40)/np.maximum(G(m,40),1e-3)[...,None]; k=np.clip(G(ok,40)*4,0,1)[...,None]; fb=fb*(1-k)+np.clip(fb*np.clip(la/np.maximum(lf,1),.5,2),0,255)*k
    e=np.clip(G(cv2.erode(ok.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(9*r_)|1,)*2)),4)*2-1,0,1)[...,None]*ok[...,None]; o=a*e+fb*(1-e); out[m]=o[m]; cov[m]=e[...,0][m]; print(part,'写真で覆えた割合',ok[m].mean().round(3))
# くつ（今は隠れている島）・余白
oth=ins&~isl['shirt']&~isl['pants']; out[oth]=src[oth]
done=ins.astype(np.uint8); al=np.clip(fill(out,done),0,255); al[ins]=out[ins]; cv2.imwrite('suit_alb.png',al)
# 面の向き：元の大きなしわ × 写真のある所は弱め ＋ 写真の細かい明暗
L=np.log(al.mean(-1)+12); sm=G(ins,1)
hgt=np.clip(G(L,.7)-G(L,9),-.4,.4)*cov*.9; dx=cv2.Sobel(hgt,cv2.CV_32F,1,0,ksize=3)*r_; dy=cv2.Sobel(hgt,cv2.CV_32F,0,1,ksize=3)*r_
n0=nrm[...,::-1].astype(np.float32)/127.5-1; k=(1-.45*cov); nx=n0[...,0]*k-dx; ny=n0[...,1]*k+dy; nn=np.stack([nx,ny,np.maximum(n0[...,2],.3)],-1); nn/=np.linalg.norm(nn,axis=-1,keepdims=True); nn[~ins]=(0,0,1); cv2.imwrite('suit_nrm.png',((nn*.5+.5)*255).clip(0,255).astype(np.uint8)[...,::-1])
cv2.imwrite('suit_v.jpg',np.hstack([cv2.resize(al,(900,900),interpolation=cv2.INTER_AREA),cv2.cvtColor((cv2.resize(cov,(900,900))*255).astype(np.uint8),cv2.COLOR_GRAY2BGR)]))
