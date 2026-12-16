FROM mcr.microsoft.com/dotnet/sdk:10.0 AS tests
WORKDIR /work
COPY build/SpamModel.targets build/
COPY src/ src/
COPY tests/ tests/
RUN dotnet test tests/Gheychi.Core.Tests -c Release && dotnet test tests/Gheychi.Infrastructure.Tests -c Release

# Match the Android NDK used by the upstream ARM64 Native AOT workflow.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS ndk
WORKDIR /opt
RUN apt-get update && apt-get install -y --no-install-recommends unzip
RUN curl -fsSL --retry 3 https://dl.google.com/android/repository/android-ndk-r27c-linux.zip -o ndk.zip \
    && echo "090e8083a715fdb1a3e402d0763c388abb03fb4e  ndk.zip" | sha1sum -c - \
    && unzip -q ndk.zip

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS android
ENV ANDROID_HOME=/opt/android JAVA_HOME=/opt/java
RUN dotnet workload install android
ENV USER=root USERNAME=root LOGNAME=root HOME=/root
WORKDIR /work
COPY build/SpamModel.targets build/
COPY src/*/*.csproj /tmp/projects/
RUN for f in /tmp/projects/*.csproj; do name=$(basename "$f" .csproj); mkdir -p src/$name; cp "$f" src/$name/; done
RUN --mount=type=cache,id=plus-nuget,target=/root/.nuget/packages dotnet restore src/Gheychi.App -p:Configuration=Release -r android-arm64
RUN --mount=type=cache,id=plus-nuget,target=/root/.nuget/packages dotnet build src/Gheychi.App --no-restore -t:InstallAndroidDependencies -p:AndroidSdkDirectory=$ANDROID_HOME -p:JavaSdkDirectory=$JAVA_HOME -p:AcceptAndroidSDKLicenses=True -p:InstallAndroidDependencies=true -p:InstallAndroidNdk=true -p:Configuration=Release -r android-arm64
COPY --from=ndk /opt/android-ndk-r27c /opt/ndk
COPY src/ src/
RUN --mount=type=cache,id=plus-nuget,target=/root/.nuget/packages --mount=type=cache,id=plus-xamarin,target=/root/.local/share/Xamarin dotnet publish src/Gheychi.App -c Release -r android-arm64 -p:AndroidSdkDirectory=$ANDROID_HOME -p:JavaSdkDirectory=$JAVA_HOME -p:AndroidNdkDirectory=/opt/ndk -p:AndroidPackageFormats=apk -o /out

RUN set -eu; export PATH="$JAVA_HOME/bin:$PATH"; tools=$(find "$ANDROID_HOME/build-tools" -name apksigner | sort -V | tail -1); \
    "$tools" verify --verbose --print-certs /out/*-Signed.apk; \
    "$(dirname "$tools")/aapt2" dump badging /out/*-Signed.apk > /tmp/badging; \
    grep "^package: name='com.rineex.gheychiplus'" /tmp/badging; \
    grep "^native-code: 'arm64-v8a'" /tmp/badging; \
    grep "android.permission.INTERNET" /tmp/badging; \
    ! grep -q "android.permission.REQUEST_INSTALL_PACKAGES" /tmp/badging

FROM scratch AS apk
COPY --from=android /out/*-Signed.apk /
