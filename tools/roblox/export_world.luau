-- Writes the world that is running now (Workspace.ImmuneArena) as JSON lines into ServerStorage.RefDump.
local Http=game:GetService("HttpService") local CS=game:GetService("CollectionService")
local function r(x,d) local k=10^(d or 3) local v=math.round(x*k)/k return if v~=v or v==0 then 0 else v end
local function v3(v,d) return {r(v.X,d),r(v.Y,d),r(v.Z,d)} end
local function cf(c) local a,t=c:ToAxisAngle() return {r(c.X),r(c.Y),r(c.Z),r(a.X*t,5),r(a.Y*t,5),r(a.Z*t,5)} end
local function seq(v,f) local o={} for _,k in v.Keypoints do table.insert(o,f(k)) end return o end
local function val(v) local t=typeof(v)
 if t=="Color3" then return "#"..v:ToHex() elseif t=="Vector3" then return v3(v) elseif t=="CFrame" then return cf(v)
 elseif t=="Vector2" then return {r(v.X),r(v.Y)} elseif t=="UDim2" then return {r(v.X.Scale),v.X.Offset,r(v.Y.Scale),v.Y.Offset}
 elseif t=="NumberRange" then return {r(v.Min),r(v.Max)}
 elseif t=="NumberSequence" then return seq(v,function(k) return {r(k.Time),r(k.Value),r(k.Envelope)} end)
 elseif t=="ColorSequence" then return seq(v,function(k) return {r(k.Time),"#"..k.Value:ToHex()} end)
 elseif t=="EnumItem" then return v.Name elseif t=="number" then return r(v,4) elseif t=="string" or t=="boolean" then return v else return tostring(v) end end
local P={
 BasePart={"Color","Material","MaterialVariant","Transparency","Reflectance","CanCollide","CanQuery","CastShadow"},
 Light={"Color","Brightness","Range","Enabled","Shadows"}, SurfaceLight={"Angle","Face"}, SpotLight={"Angle","Face"},
 Beam={"Color","Transparency","Width0","Width1","CurveSize0","CurveSize1","Segments","Brightness","LightEmission","LightInfluence","Texture","TextureLength","TextureMode","TextureSpeed","FaceCamera","ZOffset"},
 ParticleEmitter={"Color","Transparency","Size","Squash","Texture","Rate","Lifetime","Speed","SpreadAngle","Acceleration","Drag","Rotation","RotSpeed","Brightness","LightEmission","LightInfluence","EmissionDirection","Shape","ShapeStyle","ShapeInOut","ZOffset","Enabled","LockedToPart"},
 SurfaceAppearance={"Color","EmissiveStrength","EmissiveTint","AlphaMode"},
 SpecialMesh={"MeshType","Scale","Offset","MeshId","TextureId"},
 SurfaceGui={"Face","PixelsPerStud","CanvasSize","SizingMode","LightInfluence","Brightness","AlwaysOnTop"},
 GuiObject={"Position","Size","AnchorPoint","BackgroundColor3","BackgroundTransparency","Rotation","ZIndex"},
 TextLabel={"Text","TextColor3","TextSize","TextScaled","TextXAlignment","TextYAlignment","TextWrapped","TextTransparency"},
 ImageLabel={"Image","ImageColor3","ScaleType","TileSize","ImageTransparency"},
 UIStroke={"Color","Thickness"}, ProximityPrompt={"ActionText","ObjectText","HoldDuration","MaxActivationDistance"},
}
-- Left out of a line when they have this value.
local DEFAULT={Transparency=0,Reflectance=0,MaterialVariant="",CanCollide=true,CanQuery=true,CastShadow=true}
local root=workspace.ImmuneArena local ids={} local lines={} local all=root:GetDescendants()
for i,x in all do ids[x]=i end
local on={} for _,x in all do if x:IsA("JointInstance") or x:IsA("WeldConstraint") then on[x.Part1]=ids[x.Part0] end end
for i,x in all do
 local e=x:FindFirstAncestorOfClass("Model")
 if (e and e:FindFirstChildOfClass("Humanoid")) or x:IsA("JointInstance") or x:IsA("WeldConstraint") then continue end
 local o={i=i,p=ids[x.Parent] or 0,c=x.ClassName,n=x.Name,on=on[x]}
 for class,props in P do if x:IsA(class) then for _,k in props do local ok,v=pcall(function() return (x::any)[k] end)
  if ok and v~=nil then local w=val(v) if not x:IsA("BasePart") or DEFAULT[k]==nil or DEFAULT[k]~=w then o[k]=w end end end end end
 if x:IsA("BasePart") then o.cf=cf(x.CFrame) o.s=v3(x.Size) if x:IsA("Part") then o.shape=x.Shape.Name end if x:IsA("MeshPart") then o.mesh=x.MeshId o.tex=x.TextureID end end
 if x:IsA("Attachment") then o.cf=cf(x.CFrame) end
 if x:IsA("TextLabel") then o.font=x.FontFace.Family:match("[^/]+$") o.weight=x.FontFace.Weight.Name end
 if x:IsA("Beam") then o.a0=ids[x.Attachment0] o.a1=ids[x.Attachment1] end
 local at=x:GetAttributes() at.Home=nil if next(at) then o.at={} for k,v in at do o.at[k]=val(v) end end
 local tg=x:GetTags() if #tg>0 then o.tags=tg end
 table.insert(lines,Http:JSONEncode(o)) if i%400==0 then task.wait() end
end
local box=game.ServerStorage:FindFirstChild("RefDump") or Instance.new("Folder") box.Name="RefDump" box:ClearAllChildren() box.Parent=game.ServerStorage
local PAD=string.rep(" ",2100).."\n" -- keeps the preview of a big answer empty
local buf,len,n={},0,0
local function flush(last) if len==0 then return end n+=1 local s=Instance.new("StringValue") s.Name=tostring(n) s.Value=PAD..table.concat(buf,"\n")..(if last then "\n"..string.rep(" ",math.max(0,90000-len)) else "") s.Parent=box buf={} len=0 end
for _,l in lines do if len+#l+1>96000 then flush() end table.insert(buf,l) len+=#l+1 end flush(true)
return #lines.." lines, "..n.." chunks"
