// Optional developer step: npm install --no-save sharp@0.35.5 && node tools/pack.js
const sharp = require('sharp');
const fs = require('node:fs/promises');
const path = require('node:path');
const sprites = require('./sheets');
const target = path.resolve(__dirname, '../assets');
const png = (name) => path.join(target, name + '.png');

async function icon() {
    const sizes = [16,24,32,48,64,128,256];
    const entries = Buffer.alloc(6+16*sizes.length);
    entries.writeUInt16LE(1,2);
    entries.writeUInt16LE(sizes.length,4);
    const chunks = [entries];
    let offset = entries.length;
    for(const [i, size] of sizes.entries()){
        const image = await sharp(png('idle')).extract({left:30,top:0,width:494,height:395})
            .resize(size,size,{fit:'contain',background:'#00000000'}).png().toBuffer();
        const p = 6+i*16;
        entries[p] = entries[p+1] = size % 256;
        entries.writeUInt16LE(1,p+4);
        entries.writeUInt16LE(32,p+6);
        entries.writeUInt32LE(image.length,p+8);
        entries.writeUInt32LE(offset,p+12);
        chunks.push(image);
        offset+=image.length;
    }
    await fs.writeFile(path.join(target,'nuonuo.ico'),Buffer.concat(chunks));
}

async function pack() {
    await fs.mkdir(target,{recursive:true});
    const tvOnly=process.argv.includes('--television');
    if(tvOnly || process.argv.length===2) {
        const tv=sharp(path.resolve(__dirname,'../art/television.png'));
        const {data,info}=await tv.raw().toBuffer({resolveWithObject:true});
        if(info.width!==1536 || info.height!==1024 || info.channels!==4) throw Error('Check TV bezel coordinates');
        for(let a=3;a<data.length;a+=4) {
            const i=(a-3)/4,x=i%info.width,y=Math.floor(i/info.width);
            if(data[a]<12 || (x>=112 && x<1424 && y>=112 && y<701)) data[a]=0;
            else if(data[a]>=245) data[a]=255;
        }
        await sharp(data,{raw:info}).png().toFile(png('television'));
        if(tvOnly) return;
    }
    const data = {};
    const exitOnly=process.argv.includes('--exit');
    if(exitOnly || process.argv.length===2) {
        // Lock the face and collar to the same pixels. Only the lower-left
        // shoulder and arm change when she reaches out.
        let shared;
        for(const [source,id] of [['exit-peek','exitPeek'],['exit-accuse','exitAccuse']]) {
            const file=path.resolve(__dirname,'../art/'+source+'.png');
            const {data:pixels,info}=await sharp(file).raw().toBuffer({resolveWithObject:true});
            if(info.width!==1254 || info.height!==1254 || info.channels!==4) throw Error('Check portrait registration');
            if(shared) {
                for(let y=810;y<info.height;y++) for(let x=0;x<510;x++) {
                    const weight=Math.min(1,(y-810)/28,(510-x)/28);
                    const i=(y*info.width+x)*4;
                    for(let k=i;k<i+4;k++) shared[k]=Math.round(shared[k]+(pixels[k]-shared[k])*weight);
                }
            } else shared=pixels;
            // Tilt the entire plush together and crop at the desk edge.
            const rect={left:100,top:100,width:1254,height:1168};
            data[source]=[{rect,image:()=>sharp(shared,{raw:info}).rotate(-10,{background:'#00000000'}).extract(rect)}];
            await save(id,source,0,rect.height);
        }
        data['exit-bowl']=await sprites('exit-bowl');
        if(data['exit-bowl'].length!==2) throw Error('Check pointing poses');
        await save('exitWarn','exit-bowl',0,720);
        await save('exitPoint','exit-bowl',1,718);
        if(exitOnly) return;
    }
    const phone = {
        pickup: ['Sit','Draw'],
        'look-phone': ['Look','Swipe'],
        smile: ['Smile','Touch'],
        laughing: ['Grin','Chuckle'],
        chuckle: [null,'Laugh'],
        kicks: ['KickLeft','KickRight'],
        yawn: ['Doze','Stretch']
    };
    const meals = {
        empty:['Peek','Sad'],bite:['Pick','Bite'],tasty:['Raise','Happy'],
        chew:['Puff','Chew'],carry:['StepA','StepB'],hold:['Hold','Pass']
    };
    const sources = [['idle',2],['step-a',3],['step-b',3],['passing',3],['sleep',2],['snore',2],
        ['famished',2],['rise',2],['bowls',2],...Object.keys(meals).map(name=>[name,2])];
    const moveOnly = process.argv.includes('--move');
    const playOnly = process.argv.includes('--play');
    const consoleOnly = process.argv.includes('--console');
    if (!playOnly && !moveOnly && !consoleOnly) for(const [name,count] of sources.concat(Object.keys(phone).map(name=>[name,2]))) {
        const row = await sprites(name);
        if (row.length !== count) throw Error('Check alpha or framing in '+name);
        data[name]=row;
    }
    async function save(id, source, index, height){
        const {image,rect} = data[source][index];
        if (rect.height < height && !id.startsWith('play') && !id.startsWith('move')) throw Error('Small source for '+id);
        // A layered window consumes mouse events even at 1/255 opacity.
        // Discard the very faint fringe before downsampling for the desktop.
        const {data:pixels,info}=await image().raw().toBuffer({resolveWithObject:true});
        for(let a=3;a<pixels.length;a+=4){
            const opacity=pixels[a];
            if(opacity < 150) pixels[a]=Math.max(0,Math.round((opacity-85)*150/65));
        }
        await sharp(pixels,{raw:info}).resize({height}).png().toFile(png(id));
    }
    if (!playOnly && !moveOnly) {
        data.console=await sprites('console');
        if(data.console.length!==1) throw Error('Check console cutout');
        await save('console','console',0,720);
        if(consoleOnly) return;
    }
    if (!playOnly) {
        const row = data.relocate = await sprites('relocate');
        if (row.length!==6) throw Error('Check relocation sheet');
        row.sort((a,b)=>Math.floor(a.rect.top/512)-Math.floor(b.rect.top/512) || a.rect.left-b.rect.left);
        const poses = [['Reach',718],['Pull',697],['Knee',654],['Rest',603],['Bump',700],['Hurt',704]];
        for (const [i,[pose,height]] of poses.entries()) await save('move'+pose,'relocate',i,height);
        if (moveOnly) return;
    }
    // Play sheets are read across, then down. In the last cell the two
    // loose props occupy the upper and lower halves, respectively.
    const play = {
        gameback: [['Pad',632],['LeanLeft',632],['LeanRight',632],['Turn',632],['Ask',632],['Scowl',632]],
        'phone-taps': [['Pause',632],['Wonder',632],['Glare',632],['RaisePhone',632],['BellyUp',632],['BellyDown',632]],
        'game-turn': [['BackLow',632],['BackHigh',632],['RaisePad',632],['SpinBack',682],['SpinSide',660],['SpinFront',694]],
        stomp: [['Squat',571],['Jump',573],['Land',590],['Stamp',706],['Pout',709],['Mobile',104],['Controller',123]]
    };
    for (const [name,poses] of Object.entries(play)) {
        const row = data[name] = await sprites(name);
        if (row.length!==poses.length) throw Error('Check play sheet '+name);
        row.sort((a,b)=>Math.floor(a.rect.top/512)-Math.floor(b.rect.top/512) ||
            Math.floor(a.rect.left/512)-Math.floor(b.rect.left/512) || a.rect.top-b.rect.top);
        for (const [i,[pose,height]] of poses.entries()) await save('play'+pose,name,i,height);
    }
    if (playOnly) return;
    await save('idle','idle',0,720);
    await save('blink','idle',1,720);
    const gait = [
        ['step-a',0,705], ['step-b',0,711], ['step-a',1,720], ['passing',0,715],
        ['step-a',2,705], ['passing',1,711], ['step-b',1,720], ['step-b',2,715]
    ];
    for(const [i,frame] of gait.entries()) await save('walk'+i,...frame);
    for(const [i,name] of ['sleep','snore','sleep','snore'].entries())
        await save('sleep'+i, name, i>>1, 632);
    for(const [sheet,poses] of Object.entries(phone)) {
        for(const [i,pose] of poses.entries()) {
            if (pose) await save('phone'+pose,sheet,i, pose==='Stretch'?654:632);
        }
    }
    for (const [sheet,poses] of Object.entries(meals)) {
        for(const [i,pose] of poses.entries()) {
            const height = sheet==='hold'?720:sheet==='carry'?710:632;
            await save('meal'+pose,sheet,i,height);
        }
    }
    data.bowls.sort((a,b)=>a.rect.top-b.rect.top);
    await save('bowlEmpty','bowls',0,237);
    await save('bowlFull','bowls',1,294);
    await save('mealHungry','famished',0,372);
    await save('mealDrool','famished',1,367);
    await save('mealNotice','rise',0,380);
    await save('mealRise','rise',1,453);
    await icon();
}

pack().catch(e=>{console.error(e); process.exitCode=1;});
