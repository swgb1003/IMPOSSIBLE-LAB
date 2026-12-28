# 頭ぜんぶ：形（髪のふくらみ込み）と肌の画像を作る。 head.py R  写真名…（0 番目が正面）
import sys, numpy as np, cv2, view, carve, hairmask, back, ras, skin
from headbake import *
from scipy import sparse as sp
from scipy.sparse.linalg import spsolve
R=int(sys.argv[1]); names=sys.argv[2:]; d=np.load('mv.npz'); X=d['neutral']; X0=d['expr0']; EXTRA={'back':back.back_view}
G=carve.G; ex=G('skin_exterior')&~G('ears'); S1=lambda x:x
IM=[cv2.imread(f'../sd/{n}.png') for n in names]
VW=[]; XS=[]
k=0
for n in names:
    if n=='back': VW.append(back.back_view(X)[0]); XS.append(X0)
    else: VW.append(view.View(d[f'R{k}'],d[f't{k}'],float(d['K'][k]),d[f'wh{k}']/2,d[f'wh{k}'])); XS.append(d[f'expr{k}']); k+=1
# --- 髪の範囲
N=ras.vnormals(X,T); num=np.zeros(len(X)); den=np.zeros(len(X)); cv=[]
for v,im,Xk in zip(VW,IM,XS):
    h,p=hairmask.hair(im); H,W=p.shape; q,z=v.px(Xk); nape=np.clip((.004-X[:,2])/.012,0,1)*np.clip((.292-X[:,1])/.015,0,1); c=(N*v.dirs(Xk)).sum(1); zb=ras.raster(q[T],z[T],W,H)[2]; vis=z<carve.samp(np.where(zb>1e8,9,zb),q)+.004; w=np.clip(c-.12,0,1)**2*vis*(1 if v is VW[-1] else 1-.97*nape); num+=w*carve.samp(h.astype(np.float32),q); den+=w
    k_=max(3,H//90)|1; cv.append((v,cv2.morphologyEx(p.astype(np.uint8),cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(k_,k_)))>0,1.,1.))
L,A=carve.lap(T,len(X)); L_=L; m=den>1e-4; hp=spsolve((sp.diags(m*50.)+L.T@L+1e-6*sp.eye(len(X))).tocsc(),np.where(m,num/np.maximum(den,1e-9),0)*50); hp=np.clip(hp,0,1)*ex; hp[X[:,1]<.2]=0
for _ in range(2): hp=np.where(ex,hp+.5*(L@hp),0)
# --- 前髪は前へも出す（正面の写真とのずれは出ない）
fr=np.clip((N[:,2]-.25)/.3,0,1)*np.clip((hp-.4)/.3,0,1)*(X[:,1]>.32)
h,D=carve.carve2(X,cv,hp,fr,smooth=4.) if hasattr(carve,'carve2') else (carve.carve(X,cv,hp,smooth=4.)[0],N)
print('ふくらみ mm',(np.percentile(h[hp>.8],[5,50,95])*1000).round(1),'前髪',(h[fr>.5].max()*1000 if (fr>.5).any() else 0))
dY=D*h[:,None]; Y=X0+dY
# --- 焼く
mt,i,b=uv(R); cs=[]; ws=[]
for v,im,Xk,pp in zip(VW,IM,XS,cv): c,w=one(v,im,Xk+dY,mt,i,b,per=pp[1]); cs.append(c); ws.append(w if v is VW[-1] else w*(1-.97*ras.interp(i,b,(np.clip((.004-X[:,2])/.012,0,1)*np.clip((.292-X[:,1])/.015,0,1))[T[mt]][...,None])[...,0]))
n=ras.interp(i,b,ras.vnormals(Y,T)[T[mt]]); n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-9); hv=ras.interp(i,b,hp[T[mt]][...,None])[...,0]
# 光の片寄りを消して、どの写真も同じ肌の色にそろえる
TGT=skin.s2l(np.array([[[134.,164.,212.]]]))[0,0]; r_=R/2048; Hc=np.clip((hv-.12)/.35,0,1)
def even(c,w,n,keep,name):
    L=skin.s2l(c); m=skin.skinmask(c)&(w>.2)&(hv<.12)&(G_(L.mean(-1),2*r_)>.02); x,y,z=n[...,0],n[...,1],n[...,2]
    B=np.stack([np.ones_like(x),x,y,z,x*y,x*z,y*z,x*x-y*y,3*z*z-1],-1); lam=np.array([1e-3,2,2,2,14,14,14,14,14])*1.
    Yl=np.log(np.maximum(L,2e-3)); q=np.where(m.ravel())[0]; q=np.random.default_rng(1).choice(q,min(60000,len(q)),replace=False); Bq=B.reshape(-1,9)[q]; Yq=Yl.reshape(-1,3)[q]; Wq=w.ravel()[q][:,None]; r=np.ones((len(q),1))
    for _ in range(8):
        A=Bq*Wq*r; C=np.linalg.solve(A.T@Bq/len(q)*300+np.diag(lam),A.T@Yq/len(q)*300); e=np.abs(Yq-Bq@C).mean(1,keepdims=True); r=1/(1+(e/.10)**2)
    LW=np.array([.07,.72,.21]); S=B@C; md=np.median(Bq@C,0); mean=np.log(TGT); sl=S@LW; D=((mean@LW)-sl+keep*(sl-md@LW))[...,None]+((mean-mean@LW)-(md-md@LW)); print(name,'肌の色（前）',skin.l2s(np.exp(md)).round(),'光の強さ',(Bq@C).std(0).round(2))
    # 髪の所は、色の比の平均だけ弱く
    f=(1-Hc)[...,None]; o=skin.l2s(L*np.exp(np.clip(D,-1.3,.9)*f)); lm=o.mean(-1); hh=(hv>.6)[...,None]; t=np.minimum(1,(46+.35*(lm-46))/np.maximum(lm,1))[...,None]; return np.where(hh&(lm>46)[...,None],o*t,o)
G_=lambda x,s_:cv2.GaussianBlur(x.astype(np.float32),(0,0),max(.6,s_))
for k in range(len(cs)):
    nk=ras.interp(i,b,ras.vnormals(XS[k]+dY,T)[T[mt]]); nk/=np.maximum(np.linalg.norm(nk,axis=-1,keepdims=True),1e-9); cs[k]=even(cs[k],ws[k],nk,.32,names[k])
np.savez('head_raw.npz',cs=np.stack(cs).astype(np.uint8),ws=np.stack(ws),i=i,n=n.astype(np.float32),hv=hv)
# 色みの行き過ぎ（耳の裏の赤み・首のだいだい色）をおさえる
yy=ras.interp(i,b,X[T[mt]])[...,1]; xx=ras.interp(i,b,X[T[mt]])[...,0]; ts=np.log(TGT); isk=1-np.clip((hv-.15)/.3,0,1)
for k in range(len(cs)):
    l=np.log(np.maximum(skin.s2l(cs[k]),2e-3)); y_=l@np.array([.07,.72,.21]); ch=l-y_[...,None]-(ts-ts@np.array([.07,.72,.21])); lim=np.array([.34,.11,.17]); face=(yy>.19)&(np.abs(xx)<.062); lim=np.where(face[...,None],lim*1.7,lim); ch2=lim*np.tanh(ch/lim); cs[k]=cs[k]*(1-isk[...,None])+skin.l2s(np.exp(y_[...,None]+ch2+(ts-ts@np.array([.07,.72,.21]))))*isk[...,None]
# えり・シャツは消して首の肌にする
dk=lambda m,r:cv2.dilate(m.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(r*r_)|1,)*2))
for k in range(len(cs)):
    lum=cs[k].mean(-1); ne=(yy<.20)&(hv<.3); bl=ne&((cs[k][...,0]>cs[k][...,2]-14)|(lum<80)); bl=cv2.morphologyEx(bl.astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3))); ws[k]=ws[k]*(dk(bl,30)==0)
# 右の写真を左右に返して、左の影の所の代わりにする（逆も弱く）
nm=list(names); VWn=len(cs)
for a_,wt_ in (('right45',.30),('left45',.10),('prof',.35)):
    if a_ in nm: k=nm.index(a_); cs.append(cs[k][:,::-1].copy()); ws.append(ws[k][:,::-1]*wt_*np.where(np.abs(xx)>.03,1,0)*(i>=0)*(hv<.5)); names.append(a_+'の裏返し')
# 影の所は重みを下げる
tl=np.log((TGT@np.array([.07,.72,.21])))
for k in range(len(cs)):
    vd=(ws[k]>.02).astype(np.float32)*(hv<.25); lg=np.log(np.maximum(skin.s2l(cs[k])@np.array([.07,.72,.21]),1e-3)); lo=G_(lg*vd,34*r_)/np.maximum(G_(vd,34*r_),1e-3)-tl; q=np.exp(-(np.minimum(lo+.10,0)/.28)**2)*np.exp(-(np.maximum(lo-.25,0)/.35)**2); q=np.where(hv<.35,np.maximum(q,.02 if k else .05),1); ws[k]=(ws[k]*q).astype(np.float32)
fw=1+7*np.clip((n[...,2]-.25)/.35,0,1)*(np.abs(xx)<.06)*(yy>.2); pw=[(w**2.2)*(fw*1.8 if k==0 else 1) for k,w in enumerate(ws)]
al=mband(cs,pw,5 if R<2048 else 6); s=sum(ws); ok=(s>.006)&(i>=0); H_=np.clip((hv-.45)/.1,0,1)
if len(sys.argv)>2 and __import__('os').path.exists('../sd/front.png') and 'DET' in __import__('os').environ:
    q=np.load('mvd.npz'); vd=view.View(q['R'],q['t'],float(q['f']),q['wh']/2,q['wh']); im=cv2.imread('../sd/front.png'); cd,wd=one(vd,im,q['expr']+dY,mt,i,b,per=hairmask.person(im)); g_=lambda x,s_:cv2.GaussianBlur(x,(0,0),s_*R/2048)
    ld=np.log(cd.mean(-1)+8); hp_=ld-g_(ld,5.); hp_=np.clip(hp_,-.22,.12); amt=.28*np.clip((wd-.12)/.3,0,1)*(1-.3*H_); al=(al+8)*np.exp(hp_*amt)[...,None]-8
sk=fill(al,ok&(hv<.2)); far=np.clip(cv2.distanceTransform(1-(ok&(hv<.2)).astype(np.uint8),cv2.DIST_L2,5)/(90*r_),0,1)[...,None]; ng=(yy<.215)[...,None]; sk=np.where(ng,sk*(1-far)+skin.l2s(TGT*.93)*far,sk); ha=fill(al,ok&(hv>.8)); f=np.where((H_>.5)[...,None],ha,sk); ob=(ok|(i<0)).astype(np.uint8); a_=np.clip(cv2.GaussianBlur(cv2.erode(ob,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(int(17*r_)|1,)*2)).astype(np.float32),(0,0),6*r_),0,1)[...,None]*ob[...,None]; al=al*a_+f*(1-a_); al[i<0]=np.where((yy>.3)[...,None],ha,sk)[i<0]
al=np.clip(fill(al,i>=0),0,255)
# 大きなむらをならす（目・口・まゆの細かい所は残る）
sm=((hv<.2)&(i>=0)).astype(np.float32); lg=np.log(np.maximum(skin.s2l(al),2e-3)); ex_=(np.abs(lg-ts).max(-1)<.75)*sm; lo=G_(lg*ex_[...,None],60*r_)/np.maximum(G_(ex_,60*r_),2e-2)[...,None]; eg=np.zeros(len(X))
for q in('left_orbital_region','right_orbital_region','upper_lip_region','lower_lip_region','nose_region','left_brow_region','right_brow_region'): eg=np.maximum(eg,g['VG'][VN.index(q)])
eg=G_(ras.interp(i,b,eg[T[mt]][...,None])[...,0],26*r_); am=.45*np.clip(1-1.3*eg,0,1)[...,None]*G_(sm*(1-np.clip((hv-.05)/.15,0,1)),10*r_)[...,None]; lg=lg-(lo-ts)*am
# 色みをそろえる（くちびる・鼻先・耳は弱く）と、目のまわりの白っぽさをおさえる
lp=np.zeros(len(X))
for q in('upper_lip','lower_lip'): lp=np.maximum(lp,g['VG'][VN.index(q)])
lp=G_(ras.interp(i,b,lp[T[mt]][...,None])[...,0],5*r_); ears_=G_(ras.interp(i,b,G('ears').astype(float)[T[mt]][...,None])[...,0],8*r_); LW=np.array([.07,.72,.21]); y3=lg@LW; ch=lg-y3[...,None]-(ts-ts@LW); mk=sm*(np.abs(y3-ts@LW)<.6)*(1-np.clip(lp*2,0,1)); mk=np.maximum(mk,1e-5*(i>=0)); lc=G_(ch*mk[...,None],38*r_)/np.maximum(G_(mk,38*r_),1e-6)[...,None]; ly=G_((y3-ts@LW)*mk,30*r_)/np.maximum(G_(mk,30*r_),1e-6)
a1=(np.clip(1-hv/.25,0,1)*np.clip(1-1.5*lp,0,1)*(1-.6*np.clip(ears_,0,1)))[...,None]; lt=np.log(skin.s2l(np.array([106.,119.,178.]))); lt=lt-lt@LW; cur=lg-(lg@LW)[...,None]; lpm=np.clip(lp*1.4,0,1); lcl=G_(cur*lpm[...,None],30*r_)/np.maximum(G_(lpm,30*r_),1e-3)[...,None]; lg=lg+((lt-lcl)*.8*lpm[...,None]); lg=lg-lc*a1*.72-(np.maximum(ly-.02,0)*.8)[...,None]*a1
print('色みのずれ（前）',np.abs(lc[(sm>0)&(yy>.2)]).mean(0).round(3),'明るすぎ',np.percentile(ly[(sm>0)&(yy>.2)],[50,95]).round(3))
zz_=ras.interp(i,b,X[T[mt]])[...,2]; nk=np.clip((.196+.055*np.clip((.02-zz_)/.03,0,1)-yy)/.02,0,1)*np.clip((.25-hv)/.15,0,1)*(i>=0); nk=np.clip(G_(nk,8*r_)/np.maximum(G_(i>=0,8*r_),1e-3),0,1)*(i>=0); hf=lg-np.stack([G_(lg[...,q],9*r_) for q in range(3)],-1); lf=np.stack([G_(np.clip(lg[...,q]-ts[q],-.16,.08),30*r_) for q in range(3)],-1); lg=lg*(1-nk[...,None])+(ts-.03+lf*.5+np.clip(hf,-.10,.08)*.8)*nk[...,None]; al=skin.l2s(np.exp(lg))
# 耳の後ろをなめらかに：肌と髪の境をなだらかな一本の線にして、写真どうしのむらを消す
MI=g['MI'].astype(int); hs_=.5*(hp+hp[MI]); q_=hs_.copy()
for _ in range(14): q_=q_+.6*(L_@q_)
hS=np.clip(ras.interp(i,b,q_[T[mt]][...,None])[...,0],0,1); earv=ras.interp(i,b,G('ears').astype(float)[T[mt]][...,None])[...,0]; earv=G_(earv,5*r_)/np.maximum(G_(i>=0,5*r_),1e-3)
reg=np.clip((-.004-zz_)/.012,0,1)*np.clip((.300-yy)/.02,0,1)*np.clip(1-earv*1.3,0,1)*(i>=0); lg=np.log(np.maximum(skin.s2l(al),1.5e-3)); hc=np.median(lg[(hv>.9)&ok],0); t_=np.clip((hS-.30)/.42,0,1); t_=t_*t_*(3-2*t_); rn=np.random.default_rng(3).normal(0,1,(R,R)); ns_=G_(rn,1.1*r_); ns_/=ns_.std(); t_=np.clip(t_+ns_*.10*np.sin(np.pi*np.clip(t_,0,1)),0,1)
tb=(ts-.12)*(1-t_[...,None])+hc*t_[...,None]; hfb=np.clip(lg-np.stack([G_(lg[...,q],7*r_) for q in range(3)],-1),-.10,.10); al=skin.l2s(np.exp(lg*(1-reg[...,None])+(tb+hfb)*reg[...,None]))
eb=np.clip(earv,0,1)*np.clip((-.002-zz_)/.01,0,1); lg=np.log(np.maximum(skin.s2l(al),1.5e-3)); eb=(eb*(hS<.5))[...,None]; al=skin.l2s(np.exp(lg*(1-.75*eb)+(ts-.10)*.75*eb))
cv2.imwrite('head_alb_raw.png',al); cv2.imwrite('head_w.jpg',np.stack([w*255 for w in (ws+[ws[0]]*3)[:3]],-1)); cv2.imwrite('head_ok.png',(ok*255).astype(np.uint8))
bk=np.clip((-.004-X[:,2])/.012,0,1)*np.clip((.300-X[:,1])/.02,0,1); np.savez('head_geo.npz',Y=Y,X0=X0,h=h,hp=hp*(1-bk)+q_*bk,D=D)
