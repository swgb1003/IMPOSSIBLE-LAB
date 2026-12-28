# 写真の目印だけを取り出す: lmk.py 出力.npz 写真…
import sys; A=sys.argv[1:]; sys.argv=sys.argv[:1]
from fit import *
out={}
for k,path in enumerate(A[1:]):
    t=time.time(); s=sample_data_loader.load_sample(path); b=cb.CollectionBuilder.from_scenario(s.scenario,gnm_np=g,image_processor=s.image_processor)
    p=pl.ProcessorPipeline(processors=(b.processors[0],bp.IndependentImageBoxProcessor(detector=det),lp.DenseLandmarksProcessor(model=lm,refinement_steps=0),*b.processors[1:],lw.OutOfFrameWeightsProcessor()))
    o,q=p.process(cm.Collection(),pm.FittingParameters())
    if k==0:
        for n in ('landmarks','weights','correspondences','points','boxes','landmark_mask'):
            x=getattr(o,n); print(n,type(x),getattr(x,'shape',''), [ (a,getattr(getattr(x,a),'shape',None)) for a in getattr(x,'__dataclass_fields__',{})])
    out[f'l{k}']=np.asarray(o.points).reshape(-1,2); out[f'w{k}']=np.asarray(o.weights).ravel(); out['idx']=np.asarray(o.correspondences.indices); out[f'box{k}']=np.asarray(o.boxes.xyxy).ravel(); print(path,round(time.time()-t,1),'s',out[f'box{k}'])
out['EB']=np.asarray(g.expression_basis)
np.savez(A[0],**out)
