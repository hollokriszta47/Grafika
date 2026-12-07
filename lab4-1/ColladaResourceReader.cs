using Silk.NET.Maths;
using Silk.NET.OpenGL;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Xml;

namespace Szeminarium1_24_02_17_2
{
    internal class ColladaResourceReader
    {

        private readonly record struct ColladaFaceVertex(int VertexIndex, int? NormalIndex);
        private static XmlDocument ReadColladaDocument(string fileName)
        {
            XmlDocument document = new XmlDocument();

            using (Stream stream = typeof(ColladaResourceReader).Assembly.GetManifestResourceStream($"Szeminarium1_24_02_17_2.Resources.{fileName}"))
            {
                document.Load(stream);
            }
            return document;
        }

        private static XmlNamespaceManager CreateNamespaceManager(XmlDocument document)
        {
            XmlNamespaceManager namespaceManager = new XmlNamespaceManager(document.NameTable);

            namespaceManager.AddNamespace("c", document.DocumentElement.NamespaceURI);
            return namespaceManager;
        }

        private static List<float[]> ReadPositions(XmlNode mesh, XmlNamespaceManager namespaceManager)
        {
            List<float[]> positions = new List<float[]>();

            XmlNode positionInput = mesh.SelectSingleNode("c:vertices/c:input[@semantic='POSITION']", namespaceManager);
            string sourceId = positionInput.Attributes["source"].Value.TrimStart('#');

            XmlNode source = mesh.SelectSingleNode($"c:source[@id='{sourceId}']", namespaceManager);

            XmlNode floatArray = source.SelectSingleNode("c:float_array", namespaceManager);

            float[] values = ReadFloatValues(floatArray);
            for(int i = 0; i < values.Length; i += 3)
            {
                positions.Add(new float[]
                {
                       values[i],
                       values[i + 1],
                       values[i + 2]
                });
            }
            return positions;
        }

        private static void ReadOffsets(XmlNode primitive, XmlNamespaceManager namespaceManager, out int vertexOffset, out int? normalOffset, out int stride)
        {
            vertexOffset = 0;
            normalOffset = null;
            stride = 0;

            XmlNodeList inputs = primitive.SelectNodes("c:input", namespaceManager);

            foreach (XmlNode input in inputs)
            {
                string semantic = input.Attributes["semantic"].Value;
                int offset = int.Parse(input.Attributes["offset"].Value);

                if (semantic == "VERTEX")
                {
                    vertexOffset = offset;
                }
                else if (semantic == "NORMAL")
                {
                    normalOffset = offset;
                }

                stride = Math.Max(stride, offset + 1);
            }
        }
        private static List<ColladaFaceVertex[]> ReadTriangles(XmlNode mesh, XmlNamespaceManager namespaceManager)
        {
            List<ColladaFaceVertex[]> faces = new List<ColladaFaceVertex[]>();

            XmlNodeList triangles = mesh.SelectNodes("c:triangles", namespaceManager);

            foreach (XmlNode triangle in triangles)
            {
                
                ReadOffsets(triangle, namespaceManager, out int vertexOffset, out int? normalOffset, out int stride);
               
                XmlNode p = triangle.SelectSingleNode("c:p", namespaceManager);

                string[] parts = p.InnerText.Split(new char[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

                int[] indices = new int[parts.Length];

                for (int i = 0; i < parts.Length; i++)
                {
                    indices[i] = int.Parse(parts[i]);
                }

                for (int i = 0; i < indices.Length; i += 3 * stride)
                {
                    ColladaFaceVertex[] face = new ColladaFaceVertex[3];

                    for (int j = 0; j < 3; j++)
                    {
                        int start = i + j * stride;

                        int vertexIndex = indices[start + vertexOffset];
                        int? normalIndex = null;

                        if (normalOffset.HasValue)
                        {
                            normalIndex = indices[start + normalOffset.Value];
                        }

                        face[j] = new ColladaFaceVertex(vertexIndex, normalIndex);
                    }
                    faces.Add(face);
                }
            }
            return faces;

        }

        private static List<ColladaFaceVertex[]> ReadPolylist(XmlNode mesh, XmlNamespaceManager namespaceManager)
        {
            List<ColladaFaceVertex[]> faces = new List<ColladaFaceVertex[]>();

            XmlNodeList polylists = mesh.SelectNodes("c:polylist", namespaceManager);

            foreach (XmlNode polylist in polylists)
            {
                ReadOffsets(polylist, namespaceManager, out int vertexOffset, out int? normalOffset, out int stride);

                XmlNode vcount = polylist.SelectSingleNode("c:vcount", namespaceManager);

                string[] counts = vcount.InnerText.Split(new char[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

                XmlNode p = polylist.SelectSingleNode("c:p", namespaceManager);

                string[] parts = p.InnerText.Split(new char[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

                int[] indices = new int[parts.Length];

                for (int i = 0; i < parts.Length; i++)
                {
                    indices[i] = int.Parse(parts[i]);
                }

                int start = 0;

                foreach (string count in counts)
                {
                    int vertexCount = int.Parse(count);

                    ColladaFaceVertex[] face = new ColladaFaceVertex[vertexCount];

                    for (int i = 0; i < vertexCount; i++)
                    {
                        int vertexIndex = indices[start + vertexOffset];

                        int? normalIndex = null;
                        if (normalOffset.HasValue)
                        {
                            normalIndex = indices[start + normalOffset.Value];
                        }
                        face[i] = new ColladaFaceVertex(vertexIndex, normalIndex);
                        start += stride;
                    }

                    for (int i = 1; i < face.Length - 1; i++)
                    {
                        faces.Add(new ColladaFaceVertex[]
                        {
                            face[0],
                            face[i],
                            face[i + 1]
                        });
                    }
                }
            }
            return faces;
        }

        private static List<float[]> ReadNormals(XmlNode mesh, XmlNamespaceManager namespaceManager)
        {
            List<float[]> normals = new List<float[]>();

            XmlNode normalInput = mesh.SelectSingleNode(
                "c:triangles/c:input[@semantic='NORMAL'] | " + "c:polylist/c:input[@semantic='NORMAL']",
                namespaceManager
            );


            
            if(normalInput == null)
            {
                return normals;
            }

            string sourceId = normalInput.Attributes["source"].Value.TrimStart('#');

            XmlNode source = mesh.SelectSingleNode($"c:source[@id='{sourceId}']", namespaceManager);
            XmlNode floatArray = source.SelectSingleNode("c:float_array", namespaceManager);

            float[] values = ReadFloatValues(floatArray);

            for (int i = 0; i < values.Length; i += 3)
            {
                normals.Add(new float[]
                {
                   values[i],
                   values[i+1],
                   values[i+2]
                });
            }
            return normals;
        }

        private static float[] ReadFloatValues(XmlNode node)
        {
            string[] parts = node.InnerText.Split(new char[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            float[] values = new float[parts.Length];

            for(int i = 0; i < parts.Length; i++)
            {
                values[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            }
            return values;
        }


        private static Matrix4X4<float> ReadTransform(XmlNode node)
        {
            Matrix4X4<float> transform = Matrix4X4<float>.Identity;
            foreach(XmlNode child in node.ChildNodes)
            {
                switch(child.LocalName)
                {
                    case "translate":
                        float[] translation = ReadFloatValues(child);
                        transform = Matrix4X4.CreateTranslation(
                                translation[0],
                                translation[1],
                                translation[2]
                        ) * transform;
                        break;

                    case "scale":
                        float[] scale = ReadFloatValues(child);
                        transform = Matrix4X4.CreateScale(
                             scale[0],
                             scale[1],
                             scale[2]
                         ) * transform;
                        break;

                    case "rotate":
                        float[] rotation = ReadFloatValues(child);
                        var axis = new Vector3D<float>(
                                  rotation[0],
                                  rotation[1],
                                  rotation[2]
                         );

                        float angle = rotation[3] * (float)Math.PI / 180f;

                        transform = Matrix4X4.CreateFromAxisAngle(Vector3D.Normalize(axis), angle) * transform;
                        break;
                    case "matrix":
                        float[] m = ReadFloatValues(child);
                        Matrix4X4<float> matrix = new Matrix4X4<float>(
                            m[0], m[4], m[8], m[12],
                            m[1], m[5], m[9], m[13],
                            m[2], m[6], m[10], m[14],
                            m[3], m[7], m[11], m[15]
                        );

                        transform = matrix * transform;
                        break;
                }
            }
            return transform;
        }

        private static XmlNode FindGeometry(XmlDocument document, XmlNode instanceGeometry, XmlNamespaceManager namespaceManager)
        {
            string geometryId = instanceGeometry.Attributes["url"].Value.TrimStart('#');

            XmlNode geometry = document.SelectSingleNode($"//c:geometry[@id='{geometryId}']", namespaceManager);

            return geometry;
        }

        private static Matrix4X4<float> ReadWorldTransform(XmlNode node)
        {
            Matrix4X4<float> transform = ReadTransform(node);

            XmlNode parent = node.ParentNode;

            while(parent != null && parent.LocalName == "node")
            {
                transform = transform * ReadTransform(parent);

                parent = parent.ParentNode;
            }

            return transform;
        }


        private static void CreateGlArraysFromColladaArrays(float[] faceColor, List<float[]> positions, List<float[]>normals, List<ColladaFaceVertex[]>faces, List<float> glVertices, List<float>glColors, List<uint>glIndices)
        {
            Dictionary<string, int> glVertexIndices = new Dictionary<string, int>();

            foreach(var face in faces)
            {
                var aVertex = positions[face[0].VertexIndex];
                var bVertex = positions[face[1].VertexIndex];
                var cVertex = positions[face[2].VertexIndex];

                var a = new Vector3D<float>(aVertex[0], aVertex[1], aVertex[2]);
                var b = new Vector3D<float>(bVertex[0], bVertex[1], bVertex[2]);
                var c = new Vector3D<float>(cVertex[0], cVertex[1], cVertex[2]);
                
                var normal = Vector3D.Normalize(Vector3D.Cross(b - a, c - a));

                for(int i = 0; i < face.Length; i++)
                {
                    var vertex = positions[face[i].VertexIndex];
                    List<float> glVertex = new List<float>();
                    glVertex.AddRange(vertex);

                    if (face[i].NormalIndex.HasValue)
                    {
                        var objNormal = normals[face[i].NormalIndex.Value];
                        glVertex.AddRange(objNormal);
                    } 
                    else
                    {
                        glVertex.Add(normal.X);
                        glVertex.Add(normal.Y);
                        glVertex.Add(normal.Z);
                    }
                    var glVertexStringKey = string.Join(" ", glVertex);

                    if (!glVertexIndices.ContainsKey(glVertexStringKey))
                    {
                        glVertexIndices.Add(glVertexStringKey, glVertices.Count / 6);
                        glVertices.AddRange(glVertex);
                        glColors.AddRange(faceColor);
                    }
                    glIndices.Add((uint)glVertexIndices[glVertexStringKey]);
                }
            }
        }

        private static void ApplyTransform(List<float[]>positions, List<float[]>normals, Matrix4X4<float>transform)
        {
            for(int i = 0; i < positions.Count; i++)
            {
                var position = positions[i];

                float x = position[0];
                float y = position[1];
                float z = position[2];

                positions[i] = new float[]
                {
                    x * transform.M11 + y * transform.M21 + z * transform.M31 + transform.M41,
                    x * transform.M12 + y * transform.M22 + z * transform.M32 + transform.M42,
                    x * transform.M13 + y * transform.M23 + z * transform.M33 + transform.M43
                };
            }

            if(normals.Count == 0)
            {
                return;
            }

            if (!Matrix4X4.Invert(transform, out var inverse))
            {
                throw new InvalidOperationException("The transformation matrix is not invertible.");
            }

            var normalMatrix = Matrix4X4.Transpose(inverse);

            for (int i = 0; i < normals.Count; i++)
            {
                var normal = normals[i];
                float x = normal[0];
                float y = normal[1];
                float z = normal[2];

                var transformedNormal = new Vector3D<float>(
                        x * normalMatrix.M11 + y * normalMatrix.M21 + z * normalMatrix.M31,
                        x * normalMatrix.M12 + y * normalMatrix.M22 + z * normalMatrix.M32,
                        x * normalMatrix.M13 + y * normalMatrix.M23 + z * normalMatrix.M33
                 );

                transformedNormal = Vector3D.Normalize(transformedNormal);

                normals[i] = new float[]
                {
                    transformedNormal.X,
                    transformedNormal.Y,
                    transformedNormal.Z
                };
            }
        }

        private static void ReadMesh(XmlNode mesh, XmlNamespaceManager namespaceManager, Matrix4X4<float> transform, float[] faceColor, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            List<float[]> positions = ReadPositions(mesh, namespaceManager);
            List<float[]> normals = ReadNormals(mesh, namespaceManager);
            List<ColladaFaceVertex[]> faces = ReadTriangles(mesh, namespaceManager);
            faces.AddRange(ReadPolylist(mesh, namespaceManager));
            ApplyTransform(positions, normals, transform);
            CreateGlArraysFromColladaArrays(faceColor, positions, normals, faces, glVertices, glColors, glIndices);
        }

        private static void ReadScene(XmlDocument document, XmlNamespaceManager namespaceManager, float[] faceColor, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            XmlNode sceneInstance = document.SelectSingleNode("/c:COLLADA/c:scene/c:instance_visual_scene", namespaceManager);

            if (sceneInstance == null)
            {
                return;
            }

            string sceneId = sceneInstance.Attributes["url"].Value.TrimStart('#');

            XmlNode visualScene = document.SelectSingleNode($"//c:visual_scene[@id='{sceneId}']", namespaceManager);

            if (visualScene == null)
            {
                return;
            }

            XmlNodeList instances = visualScene.SelectNodes(".//c:node/c:instance_geometry", namespaceManager);
            foreach (XmlNode instance in instances)
            {
                XmlNode geometry = FindGeometry(document, instance, namespaceManager);
                if (geometry == null)
                {
                    continue;
                }
                XmlNode mesh = geometry.SelectSingleNode("c:mesh", namespaceManager);
                if (mesh == null)
                {
                    continue;
                }

                XmlNode node = instance.ParentNode;
                Matrix4X4<float> transform = ReadWorldTransform(node);
                ReadMesh(mesh, namespaceManager, transform, faceColor, glVertices, glColors, glIndices);
            }

        }

        public static unsafe GlObject CreateObjectWithColor(GL Gl, float[] faceColor, string fileName)
        {
            XmlDocument document = ReadColladaDocument(fileName);
            XmlNamespaceManager namespaceManager = CreateNamespaceManager(document);
            
            List<float> glVertices = new List<float>();
            List<float> glColors = new List<float>();
            List<uint> glIndices = new List<uint>();

            ReadScene(document, namespaceManager, faceColor, glVertices, glColors, glIndices);

            if(glIndices.Count == 0)
            {
                throw new InvalidOperationException("No geometry was loaded from the COLLADA file.");
            }

            uint vao = Gl.GenVertexArray();
            Gl.BindVertexArray(vao);

            return ObjResourceReader.CreateOpenGlObject(Gl, vao, glVertices, glColors, glIndices);
        }
    }
}