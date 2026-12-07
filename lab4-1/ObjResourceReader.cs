using Silk.NET.Maths;
using Silk.NET.OpenGL;
using System.Globalization;

namespace Szeminarium1_24_02_17_2
{
    internal class ObjResourceReader
    {

        private readonly record struct ObjFaceVertex(int VertexIndex, int? NormalIndex);

        private static ObjFaceVertex ParseFaceVertex(string value)
        {
            string[] parts = value.Split('/');

            int vertexIndex = int.Parse(parts[0]);
            int? normalIndex = null;

            if(parts.Length >= 3 && parts[2] != "")
            {
                normalIndex = int.Parse(parts[2]);
            } 
            return new ObjFaceVertex(vertexIndex, normalIndex);
        }
        public static unsafe GlObject CreateObjectWithColor(GL Gl, float[] faceColor, string fileName)
        {
            uint vao = Gl.GenVertexArray();
            Gl.BindVertexArray(vao);

            List<float[]> objVertices;
            List<float[]> objNormals;
            List<ObjFaceVertex[]> objFaces;

            ReadObjData(fileName, out objVertices, out objNormals, out objFaces);

            List<float> glVertices = new List<float>();
            List<float> glColors = new List<float>();
            List<uint> glIndices = new List<uint>();

            CreateGlArraysFromObjArrays(faceColor, objVertices, objNormals, objFaces, glVertices, glColors, glIndices);

            return CreateOpenGlObject(Gl, vao, glVertices, glColors, glIndices);
        }

        internal static unsafe GlObject CreateOpenGlObject(GL Gl, uint vao, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            uint offsetPos = 0;
            uint offsetNormal = offsetPos + (3 * sizeof(float));
            uint vertexSize = offsetNormal + (3 * sizeof(float));

            uint vertices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, vertices);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glVertices.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetPos);
            Gl.EnableVertexAttribArray(0);

            Gl.EnableVertexAttribArray(2);
            Gl.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetNormal);

            uint colors = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, colors);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glColors.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 0, null);
            Gl.EnableVertexAttribArray(1);

            uint indices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ElementArrayBuffer, indices);
            Gl.BufferData(GLEnum.ElementArrayBuffer, (ReadOnlySpan<uint>)glIndices.ToArray().AsSpan(), GLEnum.StaticDraw);

            // release array buffer
            Gl.BindBuffer(GLEnum.ArrayBuffer, 0);
            uint indexArrayLength = (uint)glIndices.Count;

            return new GlObject(vao, vertices, colors, indices, indexArrayLength, Gl);
        }

        private static unsafe void CreateGlArraysFromObjArrays(float[] faceColor, List<float[]> objVertices, List<float[]> objNormals, List<ObjFaceVertex[]> objFaces, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            Dictionary<string, int> glVertexIndices = new Dictionary<string, int>();

            foreach (var objFace in objFaces)
            {
                var aObjVertex = objVertices[objFace[0].VertexIndex - 1];
                var a = new Vector3D<float>(aObjVertex[0], aObjVertex[1], aObjVertex[2]);
                var bObjVertex = objVertices[objFace[1].VertexIndex - 1];
                var b = new Vector3D<float>(bObjVertex[0], bObjVertex[1], bObjVertex[2]);
                var cObjVertex = objVertices[objFace[2].VertexIndex - 1];
                var c = new Vector3D<float>(cObjVertex[0], cObjVertex[1], cObjVertex[2]);

                var normal = Vector3D.Normalize(Vector3D.Cross(b - a, c - a));

                // process 3 vertices
                for (int i = 0; i < objFace.Length; ++i)
                {
                    var objVertex = objVertices[objFace[i].VertexIndex - 1];

                    // create gl description of vertex
                    List<float> glVertex = new List<float>();

                    glVertex.AddRange(objVertex);
                    if (objFace[i].NormalIndex.HasValue)
                    {
                        var objNormal = objNormals[objFace[i].NormalIndex.Value - 1];
                        glVertex.AddRange(objNormal);
                    } else { 
                        glVertex.Add(normal.X);
                        glVertex.Add(normal.Y);
                        glVertex.Add(normal.Z);
                        }
                    // add textrure, color

                    // check if vertex exists
                    var glVertexStringKey = string.Join(" ", glVertex);
                    if (!glVertexIndices.ContainsKey(glVertexStringKey))
                    {
                        glVertices.AddRange(glVertex);
                        glColors.AddRange(faceColor);
                        glVertexIndices.Add(glVertexStringKey, glVertexIndices.Count);
                    }

                    // add vertex to triangle indices
                    glIndices.Add((uint)glVertexIndices[glVertexStringKey]);
                }
            }
        }

        private static unsafe void ReadObjData(string fileName, out List<float[]> objVertices, out List<float[]> objNormals, out List<ObjFaceVertex[]> objFaces)
        {
            objVertices = new List<float[]>();
            objNormals = new List<float[]>();
            objFaces = new List<ObjFaceVertex[]>();
            using (Stream objStream = typeof(ObjResourceReader).Assembly.GetManifestResourceStream($"Szeminarium1_24_02_17_2.Resources.{fileName}"))
            using (StreamReader objReader = new StreamReader(objStream))
            {
                while (!objReader.EndOfStream)
                {
                    var line = objReader.ReadLine()?.Trim();

                    if (String.IsNullOrEmpty(line) || line.StartsWith("#"))
                        continue;

                    var parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    var lineClassifier = parts[0];
                    var lineData = parts.Skip(1).ToArray();

                    switch (lineClassifier)
                    {
                        case "v":
                            float[] vertex = new float[3];
                            for (int i = 0; i < vertex.Length; ++i)
                                vertex[i] = float.Parse(lineData[i], CultureInfo.InvariantCulture);
                            objVertices.Add(vertex);
                            break;

                        case "vn":
                            float[] normal = new float[3];
                            for (int i = 0; i < 3; ++i)
                            {
                                normal[i] = float.Parse(lineData[i], CultureInfo.InvariantCulture);
                            }

                              objNormals.Add(normal);
                              break;

                        case "f":
                            ObjFaceVertex[] face = new ObjFaceVertex[lineData.Length];
                            for(int i = 0; i < face.Length; i++)
                            {
                                face[i] = ParseFaceVertex(lineData[i]);
                            }

                            for(int i = 1; i < face.Length - 1; i++)
                            {
                                objFaces.Add(new ObjFaceVertex[]
                                {
                                       face[0],
                                       face[i],
                                       face[i+1]
                                });
                            }
                            break;
                    }
                }
            }
        }
    }
}
