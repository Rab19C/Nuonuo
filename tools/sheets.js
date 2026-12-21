// Extract separate sprites from transparent production sheets. No chroma key.
const sharp = require('sharp');
const path = require('node:path');

async function sprites(name) {
    const file = path.join(__dirname, '..', 'art', name + '.png');
    const {data, info} = await sharp(file).raw().toBuffer({resolveWithObject:true});
    const {width:w, height:h, channels} = info;
    if (channels !== 4 || data[3] > 10) throw Error(name + ' requires native transparency');
    const todo = new Int32Array(w*h);
    const seen = new Uint8Array(w*h);
    const bounds = [];
    for(let i=0;i<w*h;i++){
        if(seen[i] || data[i*4+3] < 72) continue;
        let n=1, left=w, top=h, right=0, bottom=0;
        seen[i]=1;
        todo[0]=i;
        for(let j=0;j<n;j++){
            const p=todo[j], x=p%w, y=Math.floor(p/w);
            left=Math.min(x,left); right=Math.max(x,right);
            top=Math.min(y,top); bottom=Math.max(y,bottom);
            for(const q of [p-1,p+1,p-w,p+w]){
                if(q>=0 && q<w*h && !seen[q] && data[q*4+3]>=72) {
                    seen[q]=1; todo[n++]=q;
                }
            }
        }
        if(n>w*h*0.012) bounds.push({left,top,width:right-left+1,height:bottom-top+1});
    }
    bounds.sort((a,b)=>a.left-b.left);
    return bounds.map(rect=>({rect, image:()=>sharp(file).extract(rect)}));
}
module.exports = sprites;
if (require.main === module) (async()=>{
    for(const name of process.argv.slice(2)) console.log(name, (await sprites(name)).map(s=>s.rect));
})();
