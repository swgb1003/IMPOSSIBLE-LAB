# 目の画像（白目・茶色の虹彩・ひとみ）と、頭の部品を Blender 用にまとめる
import numpy as np, cv2, ras
g=np.load('gh.npz'); T=g['T']; TT=g['TT']; TU=g['TU']; VN=list(g['VN']); G=lambda n:g['VG'][VN.index(n)]>.5
geo=np.load('head_geo.npz'); X0=geo['X0']; R=512; rng=np.random.default_rng(3); out={}
for s,tile in(('left',1002),('right',1004)):
    m=np.where(TT==tile)[0]; U=TU[m].copy(); U-=np.floor(U.reshape(-1,2).min(0)); P=np.stack([U[...,0]*R,(1-U[...,1])*R],-1); i,b,_=ras.raster(P,np.zeros(P.shape[:2]),R,R)
    v=G(s+'_eye'); e=X0[v]; ir=X0[v&G('irises')]; pc=X0[v&G('pupils')].mean(0); X=ras.interp(i,b,X0[T[m]]); c=np.median(X0[np.unique(T[m])],0); c=np.array([ir[:,0].mean(),ir[:,1].mean(),0]); rr=np.hypot(X[...,0]-c[0],X[...,1]-c[1])*1000; th=np.arctan2(X[...,1]-c[1],X[...,0]-c[0]); Ri=np.hypot(ir[:,0]-c[0],ir[:,1]-c[1]).max()*1000
    fw=X[...,2]>X0[np.unique(T[m]),2].mean(); print(s,'虹彩の半径 mm',Ri.round(2))
    Ri=5.9; stre=np.interp((th+np.pi)/(2*np.pi)*360,np.arange(361),cv2.GaussianBlur(rng.normal(0,1,(1,361)),(0,0),1.1).ravel()*1.4)
    t=np.clip(rr/Ri,0,1); t1=t[...,None]; iris=np.stack([13+10*t,20+18*t,33+30*t],-1)*(1+.22*stre[...,None]*np.clip((t1-.3)*2,0,1)); iris*=np.clip((1.06-t)/.22,.28,1)[...,None]
    pup=np.clip((rr-1.75)/.35,0,1)[...,None]; iris=iris*pup+np.array([6,6,7])*(1-pup)
    d=np.clip((rr-Ri)/9,0,1)[...,None]; scl=np.array([160,168,180])*(1-d)+np.array([116,124,160])*d; y=(X[...,1]-c[1])*1000; sh=np.clip(1-.42*np.clip((y-1.0)/3.6,0,1)-.12*np.clip((-y-3)/3,0,1),0,1)[...,None]
    k=np.clip((rr-Ri+.35)/.7,0,1)[...,None]; I=(iris*(1-k)+scl*k)*sh; I[~fw]=scl[~fw]; I[i<0]=(150,155,170); cv2.imwrite(f'eye_{s}.png',np.clip(I,0,255))
ext=G('skin_exterior'); k=np.where((TT==1001)&~(G('mouth_sock')[T].all(1)))[0]; e1=np.where(TT==1002)[0]; e2=np.where(TT==1004)[0]
def uvn(q): u=TU[q].copy(); return u-np.floor(u.reshape(-1,2).min(0))
np.savez('head_mesh.npz',V=geo['Y'],V0=X0,T=T[k],U=uvn(k),TL=T[e1],UL=uvn(e1),TR=T[e2],UR=uvn(e2),h=geo['h'],hp=geo['hp'])
print('頭の三角形',len(k),'目',len(e1)+len(e2))
