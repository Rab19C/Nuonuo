const sharp = require('sharp');
(async()=>{
    for (const [sheet, name, height, minFrames] of [['videos','videos',336,70],['exit','exit',420,55],['companion','companion',420,45],['move','move',338,70],['play','play',356,40],['poses','preview',248,16],['phone','phone',248,16],
        ['meal','meal',248,16],['carry','carry',408,4],['hunger','hunger',380,19]]) {
        if(process.argv.includes('--videos') && sheet!=='videos') continue;
        if(process.argv.includes('--exit') && sheet!=='exit') continue;
        if(process.argv.includes('--companion') && sheet!=='companion') continue;
        if(process.argv.includes('--move') && sheet!=='move') continue;
        if(process.argv.includes('--play') && sheet!=='play') continue;
        const {data,info} = await sharp('build/'+sheet+'.png').removeAlpha().raw().toBuffer({resolveWithObject:true});
        const delay = sheet==='videos' ? Array.from({length:info.height/height},(_,i)=>i%3===1?90:80) :
            sheet==='exit' ? Array(info.height/height).fill(50) :
            sheet==='companion' ? Array(info.height/height).fill(100) :
            sheet==='move' ? Array(193).fill(80) :
            sheet==='play' ? [...Array(82).fill(100),...Array(62).fill(50),...Array(31).fill(100)] :
            sheet==='carry' ? [220,230,220,230] :
            sheet==='hunger' ? [1900,1300,400,400,...Array(12).fill(50),...Array(24).fill(100)] :
            Array.from({length:64},(_,i)=>sheet!=='poses'?100:(i%5===0?120:110));
        const file = 'dist/nuonuo-'+name+'.gif';
        await sharp(data,{raw:{...info,pageHeight:info.height/delay.length}})
            .gif({delay,loop:0,dither:0.45,effort:5}).toFile(file);
        const gif = await sharp(file,{animated:true}).metadata();
        if(gif.pages<minFrames || gif.pageHeight!==height ||
            gif.delay.reduce((n,d)=>n+d,0)!==delay.reduce((n,d)=>n+d,0))
            throw Error('Unexpected GIF timing or geometry');
        console.log('PASS '+name+' GIF: '+gif.pages+' frames, '+gif.width+' x '+gif.pageHeight);
    }
})().catch(e=>{console.error(e);process.exitCode=1;});
