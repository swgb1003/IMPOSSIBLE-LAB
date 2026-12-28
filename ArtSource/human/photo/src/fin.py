# 新しい頭を今の体（T の姿勢）に合わせて置く。えりの中は今の体の形になじませ、骨の重みを移す
import numpy as np, ras, carve
from scipy.spatial import cKDTree
r=np.load('rest.npz'); m=np.load('head_mesh.npz'); B=list(r['bones']); OY,DZ=-.023,1.325
c=lambda v:np.stack([v[:,0],-v[:,2]+OY,v[:,1]+DZ],1)
V,V0=c(m['V']),c(m['V0']); T=m['T']; bv,bt,bw=r['Body/v'],r['Body/t'],r['Body/w']; isl=(np.abs(bv[:,0])<.3)&(bv[:,2]>1.2)
bt=bt[isl[bt].all(1)]; rng=np.random.default_rng(0); a=rng.random((len(bt)*40,2)); f=a.sum(1)>1; a[f]=1-a[f]; tt=np.repeat(bt,40,0); S=bv[tt[:,0]]*(1-a.sum(1))[:,None]+bv[tt[:,1]]*a[:,:1]+bv[tt[:,2]]*a[:,1:]
nb=ras.vnormals(bv,bt); SN=nb[tt[:,0]]
used=np.unique(T); k=cKDTree(S); P=V.copy()
# 胸元まで届くように、前の下の方を引きのばす
z=P[:,2]; fr=np.clip((-.0-P[:,1])/.03,0,1); lo=np.clip(1.45-z,0,None); P[:,2]=z-lo*1.1*fr
w=np.clip((1.512-V0[:,2])/.05,0,1); w=w*w*(3-2*w)
# あごは動かさない（首より前へ出ている所）
gh=np.load('gh.npz'); hw=gh['SW'][1]; w=w*np.clip((1-hw)*4,0,1)
for it in range(3):
    d,j=k.query(P[used]); q=np.zeros_like(P); q[used]=S[j]; P=P*(1-w[:,None]*.8)+q*(w[:,None]*.8)
L,A=carve.lap(T,len(P)); zone=(w>.02)[:,None]*1.
for _ in range(12): P=P+zone*.5*(L@P)
d,j=k.query(P[used]); q=np.zeros_like(P); q[used]=S[j]-SN[j]*.0005; ww=(np.clip((w-.6)/.4,0,1))[:,None]; P=P*(1-ww)+q*ww
kv=cKDTree(bv[isl]); d,j=kv.query(P,k=4); wt=1/(d+1e-4); W=(bw[isl][j]*wt[...,None]).sum(1)/wt.sum(1)[:,None]; hb=B.index('head'); top=np.clip((V0[:,2]-1.545)/.03,0,1)[:,None]; one=np.zeros(len(B)); one[hb]=1; W=W*(1-top)+one*top; W/=W.sum(1,keepdims=True)
np.savez('head_fin.npz',V=P,T=T,U=m['U'],TL=m['TL'],UL=m['UL'],TR=m['TR'],UR=m['UR'],W=W,h=m['h'],hp=m['hp'],V0=V0)
print('高さ',P[used,2].max().round(4),'横',np.ptp(P[used,0]).round(3)); 
for z in(1.42,1.46,1.50,1.54):
    a_=P[used][np.abs(P[used][:,2]-z)<.006]; print(z,a_.min(0)[:2].round(3),a_.max(0)[:2].round(3))
